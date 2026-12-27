using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.Identity.Tests;

// As dotnet new moderato-app --auth local --single-tenant: no app users, the roles are claims of the accounts.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingLocalAccounts(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    private const string Users = "/api/moderato/identity/users";
    private const string Password = "Own-password-1";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_admin_gives_a_one_time_password_that_works_until_the_user_chose_an_own_one()
    {
        await using var app = await StartAsync();
        using var admin = await SignedInAsync(app, await AddAsync(app, "otp-admin", "admin"));
        var user = await AddAsync(app, "otp-user", "clerk");
        using var before = await SignedInAsync(app, user);

        using var response = await admin.SendJsonAsync(HttpMethod.Post, $"{Users}/{user.Id}/one-time-password");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        var given = (await response.Content.ReadFromJsonAsync<OneTimePasswordResponse>(Cancel))!.Password;
        using var session = await before.FetchAsync(Users + "/access");
        using var browser = CreateBrowser(app);
        using var old = await SignInAsync(browser, user.UserName!, Password);
        using var once = await SignInAsync(browser, user.UserName!, given);

        Assert.True(response.Headers.CacheControl!.NoStore);
        await session.AssertStatusAsync(HttpStatusCode.Unauthorized);
        await old.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Equal("change-password", (await once.JsonAsync()).GetProperty("step").GetString());
        Assert.True((await UserAsync(admin, user.Id)).HasOneTimePassword);
        var records = await database.Database.ReadOutboxAsync("identity", cancellationToken: Cancel);
        Assert.Contains(records, IsRecord);
        Assert.All(
            records,
            record => Assert.DoesNotContain(given, record.Body.ToString(), StringComparison.Ordinal));

        bool IsRecord(OutboxMessageRow record) =>
            record.Body.TryGetProperty("scopeKey", out var key)
            && key.GetString() == "audit.identity.one-time-password-set"
            && record.Body.GetProperty("entityId").GetString() == user.Id.ToString();
    }

    [Fact]
    public async Task A_user_locked_out_by_wrong_passwords_can_use_the_one_time_password()
    {
        await using var app = await StartAsync();
        using var admin = await SignedInAsync(app, await AddAsync(app, "locked-admin", "admin"));
        var user = await AddAsync(app, "locked-user");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
            await users.SetLockoutEndDateAsync(
                (await users.FindByIdAsync(user.Id.ToString()))!,
                DateTimeOffset.MaxValue);
        }

        using var response = await admin.SendJsonAsync(HttpMethod.Post, $"{Users}/{user.Id}/one-time-password");
        var given = (await response.Content.ReadFromJsonAsync<OneTimePasswordResponse>(Cancel))!.Password;
        using var browser = CreateBrowser(app);
        using var signIn = await SignInAsync(browser, user.UserName!, given);

        await signIn.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Nobody_takes_over_an_account_that_may_do_more_or_skips_the_own_password()
    {
        await using var app = await StartAsync();
        var boss = await AddAsync(app, "more-admin", "admin");
        var support = await AddAsync(app, "more-support", "support");
        using var browser = await SignedInAsync(app, support);

        using var more = await browser.SendJsonAsync(HttpMethod.Post, $"{Users}/{boss.Id}/one-time-password");
        using var own = await browser.SendJsonAsync(HttpMethod.Post, $"{Users}/{support.Id}/one-time-password");

        await more.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.permissions-not-held");
        await own.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.own-password");
    }

    [Fact]
    public async Task The_page_of_an_account_shows_its_name_and_the_permissions_of_its_role_claims()
    {
        await using var app = await StartAsync();
        using var admin = await SignedInAsync(app, await AddAsync(app, "local-admin", "admin"));
        var user = await AddAsync(app, "local-user", "clerk");

        using var edited = await admin.SendJsonAsync(
            HttpMethod.Put,
            $"{Users}/{user.Id}",
            new { displayName = " Ada Lovelace " });
        using var empty = await admin.SendJsonAsync(
            HttpMethod.Put,
            $"{Users}/{user.Id}",
            new { displayName = "  " });
        var read = await UserAsync(admin, user.Id);
        var permissions = await ReadAsync<UserPermissionsResponse>(admin, $"{Users}/{user.Id}/permissions");

        await edited.AssertStatusAsync(HttpStatusCode.NoContent);
        await empty.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Equal(("Ada Lovelace", "local-user"), (read.DisplayName, read.UserName));
        Assert.Equal((false, true, false), (read.IsExternal, read.HasPassword, read.HasOneTimePassword));
        Assert.False(permissions.HasExternalRoles);
        Assert.Equal(["clerk"], permissions.Roles.Select(role => role.Name));
        Assert.Empty(permissions.AssignableRoles);
        Assert.Equal(["orders.read"], permissions.Permissions.Select(permission => permission.Permission));
    }

    [Fact]
    public async Task The_accounts_are_found_by_role_and_blocked()
    {
        await using var app = await StartAsync();
        using var admin = await SignedInAsync(app, await AddAsync(app, "find-admin", "admin"));
        var clerk = await AddAsync(app, "find-clerk", "clerk");
        using var browser = await SignedInAsync(app, clerk);

        using var found = await admin.SendJsonAsync(
            new HttpMethod("QUERY"),
            Users,
            new { search = "find-", role = "clerk" });
        using var blocked = await admin.SendJsonAsync(HttpMethod.Post, $"{Users}/{clerk.Id}/disable");
        using var after = await browser.FetchAsync(Users + "/access");
        var access = await ReadAsync<UserAccessResponse>(admin, Users + "/access");

        var items = (await found.JsonAsync()).GetProperty("items");
        Assert.Equal("find-clerk", Assert.Single(items.EnumerateArray()).GetProperty("displayName").GetString());
        await blocked.AssertStatusAsync(HttpStatusCode.NoContent);
        await after.AssertStatusAsync(HttpStatusCode.Unauthorized);
        Assert.Equal(["admin", "clerk", "support"], access.Roles.Select(role => role.Role));
        Assert.True(access is { CanSetOneTimePassword: true, CanEdit: true, CanReadRoles: true });
    }

    private static async Task<IdentityModuleUser> AddAsync(WebApplication app, string name, params string[] roles)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var user = new IdentityModuleUser(name);
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        await users.AddClaimsAsync(user, roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return user;
    }

    private static async Task<Browser> SignedInAsync(WebApplication app, IdentityModuleUser user)
    {
        var browser = CreateBrowser(app);
        using var response = await SignInAsync(browser, user.UserName!, Password);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return browser;
    }

    private static async Task<HttpResponseMessage> SignInAsync(Browser browser, string userName, string password)
    {
        const string steps = BffDefaults.SignInStepsPath;
        using var identified = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{steps}/identifier",
            new { userName, returnUrl = "/" });
        return await browser.SendJsonAsync(HttpMethod.Post, $"{steps}/password", new { password });
    }

    private static Browser CreateBrowser(WebApplication app) =>
        new(app.GetTestServer(), app.Services.GetRequiredService<TimeProvider>());

    private static Task<UserResponse> UserAsync(Browser browser, Guid user) =>
        ReadAsync<UserResponse>(browser, $"{Users}/{user}");

    private static async Task<T> ReadAsync<T>(Browser browser, string path)
    {
        using var response = await browser.SendJsonAsync(HttpMethod.Get, path);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }

    private async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        var settings = new Dictionary<string, string?>
        {
            ["Moderato:Bff:RolePermissions:clerk:0"] = "orders.read",
            ["Moderato:Bff:RolePermissions:support:0"] = IdentityPermissions.UsersSetOneTimePassword,
        };
        foreach (var (index, permission) in IdentityPermissions.All.Append("orders.read").Index())
            settings[$"Moderato:Bff:RolePermissions:admin:{index}"] = permission;
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Configuration.AddTestPepper();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddKeyedSingleton<IDistributedCache>(BffDefaults.SessionStoreKey, new FakeTimeCache(time));
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoETags();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddPermissions("orders.read");
        builder.AddModeratoBff();
        builder.AddMessagingWithoutRelay();
        builder.AddIdentityModule(
            identity => identity.UseSqlServer(database.Database.ConnectionString).ManageUsers());
        builder.AddModeratoBffLocalSignIn<IdentityModuleUser>();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoBff();
        app.UseModeratoCurrentUser();
        app.UseAuthorization();
        app.MapModeratoBff();
        app.MapGroup("").RequireBffCsrfHeader().MapModules();
        await app.StartAsync(Cancel);
        return app;
    }
}
