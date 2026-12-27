using Moderato.Modules.Identity.Infrastructure.Database;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SigningInWithStoredAppUsers(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    [Fact]
    public async Task A_user_who_signs_in_again_after_a_restart_keeps_the_same_app_user_id()
    {
        string? first;
        await using (var app = await StartAsync())
            first = await SignInAsync(app, new FakeOidcUser("restart", "Jan"));

        await using var restarted = await StartAsync();
        var second = await SignInAsync(restarted, new FakeOidcUser("restart", "Jan"));

        Assert.NotNull(first);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Two_first_sign_ins_at_the_same_moment_create_one_app_user()
    {
        await using var app = await StartAsync();

        var ids = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => SignInAsync(app, new FakeOidcUser("twice", "Twice at once"))));

        Assert.Single(ids.Distinct());
        Assert.Equal(1, await CountUsersAsync(app, "Twice at once"));
    }

    [Fact]
    public async Task A_login_that_is_taken_creates_nothing()
    {
        await using var app = await StartAsync();
        var login = new UserLoginInfo("oidc|https://idp.test/", "taken", null);
        var first = new AppUser(AppUserId.New(app.Time), "First") { Roles = ["teller"] };
        var second = new AppUser(AppUserId.New(app.Time), "Second") { Roles = ["teller"] };

        Assert.True(await InStoreAsync(app, store => store.CreateAsync(first, login, Cancel)));
        Assert.False(await InStoreAsync(app, store => store.CreateAsync(second, login, Cancel)));

        Assert.Null(await InStoreAsync(app, store => store.FindByIdAsync(second.Id, Cancel)));
        Assert.Equal(
            first.Id,
            (await InStoreAsync(app, store => store.FindByLoginAsync(login.LoginProvider, "taken", Cancel)))!.Id);
    }

    [Fact]
    public async Task A_login_belongs_to_one_app_user()
    {
        await using var app = await StartAsync();
        var one = new AppUser(AppUserId.New(app.Time), "One");
        var two = new AppUser(AppUserId.New(app.Time), "Two");
        var extra = new UserLoginInfo("windows", "S-1-5-21-7", "Windows");
        await InStoreAsync(app, store => store.CreateAsync(one, new("oidc", "one", null), Cancel));
        await InStoreAsync(app, store => store.CreateAsync(two, new("oidc", "two", null), Cancel));

        Assert.True(await InStoreAsync(app, store => store.AddLoginAsync(one.Id, extra, Cancel)));
        Assert.True(await InStoreAsync(app, store => store.AddLoginAsync(one.Id, extra, Cancel)));
        Assert.False(await InStoreAsync(app, store => store.AddLoginAsync(two.Id, extra, Cancel)));

        Assert.Equal(["S-1-5-21-7", "one"],
            (await InStoreAsync(app, store => store.GetLoginsAsync(one.Id, Cancel)))
                .Select(login => login.ProviderKey).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Provider_keys_that_differ_in_case_only_are_two_app_users()
    {
        await using var app = await StartAsync();

        Assert.NotEqual(
            await SignInAsync(app, new FakeOidcUser("Case-Key", "Upper")),
            await SignInAsync(app, new FakeOidcUser("case-key", "Lower")));
    }

    [Fact]
    public async Task An_unknown_login_with_a_known_email_makes_no_second_app_user_when_the_app_refuses()
    {
        await using var app = await StartAsync();
        var account = new IdentityModuleUser("an@contoso.test") { Email = "an@contoso.test" };
        await using (var scope = app.Services.CreateAsyncScope())
            Assert.True(
                (await scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>().CreateAsync(
                    account)).Succeeded);
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(
            browser,
            new FakeOidcUser("an-1", "An") { Email = "an@contoso.test" });

        Assert.Equal("/sign-in-refused?reason=email-known", callback.Headers.Location?.ToString());
        Assert.Empty(
            await InStoreAsync(app, store => store.GetLoginsAsync(AppUserId.From(account.Id), Cancel)));
    }

    [Fact]
    public async Task A_disabled_app_user_cannot_sign_in_and_loses_the_session()
    {
        await using var app = await StartAsync(("Moderato:Identity:RoleRefresh", "EveryRequest"));
        var person = new FakeOidcUser("disabled", "Disabled");
        using var signedIn = await app.SignedInBrowserAsync(person);
        var id = AppUserId.Parse((await SubjectAsync(signedIn))!, null);
        var user = (await InStoreAsync(app, store => store.FindByIdAsync(id, Cancel)))!;

        await InStoreAsync(app, async store =>
        {
            await store.UpdateAsync(user with { IsEnabled = false }, Cancel);
            return true;
        });

        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(browser, person);
        Assert.Equal(BffDefaults.SignInRefusedPath, callback.Headers.Location!.OriginalString);
        using var me = await signedIn.FetchAsync("/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task A_disabled_local_account_cannot_sign_in_with_its_password()
    {
        await using var app = await StartAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<IdentityModuleUser>>();
        var user = new IdentityModuleUser("eve@contoso.test") { IsEnabled = false };
        Assert.True((await signIn.UserManager.CreateAsync(user, "Correct-horse-1")).Succeeded);

        var result = await signIn.CheckPasswordSignInAsync(user, "Correct-horse-1", lockoutOnFailure: false);

        Assert.True(result.IsNotAllowed);
    }

    [Fact]
    public async Task The_roles_are_kept_after_a_restart()
    {
        var id = AppUserId.From(Guid.CreateVersion7());
        await using (var app = await StartAsync())
        {
            var user = new AppUser(id, "Roles") { Roles = ["teller", "auditor"] };
            await InStoreAsync(app, store => store.CreateAsync(user, new("oidc", "roles", null), Cancel));
            await InStoreAsync(app, async store =>
            {
                await store.UpdateAsync(user with { Roles = ["admin", "teller"] }, Cancel);
                return true;
            });
        }

        await using var restarted = await StartAsync();

        Assert.Equal(
            ["admin", "teller"],
            (await InStoreAsync(restarted, store => store.FindByIdAsync(id, Cancel)))!.Roles);
    }

    [Fact]
    public async Task Role_changes_at_the_same_moment_all_succeed_and_leave_a_disabled_user_disabled()
    {
        await using var app = await StartAsync();
        var user = new AppUser(AppUserId.New(app.Time), "Parallel") { IsEnabled = false, Roles = ["old"] };
        await InStoreAsync(app, store => store.CreateAsync(user, new("oidc", "parallel", null), Cancel));

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => InStoreAsync(app, async store =>
        {
            await store.SetRolesAsync(user.Id, ["new", "teller"], Cancel);
            return true;
        })));

        var changed = (await InStoreAsync(app, store => store.FindByIdAsync(user.Id, Cancel)))!;
        Assert.Equal(["new", "teller"], changed.Roles);
        Assert.False(changed.IsEnabled);
    }

    [Fact]
    public async Task Other_groups_at_the_provider_change_the_open_sessions_and_end_none()
    {
        var jan = new FakeOidcUser("regrouped", "Jan") { Claims = Groups("tellers") };
        await using var app = await StartAsync(
            ("Moderato:Identity:RoleSource:Kind", "Claims"),
            ("Moderato:Identity:RoleSource:Schemes:0", BffDefaults.OpenIdConnectScheme),
            ("Moderato:Identity:ClaimMappings:0:ClaimType", "groups"),
            ("Moderato:Identity:ClaimMappings:0:Value", "tellers"),
            ("Moderato:Identity:ClaimMappings:0:Role", "teller"),
            ("Moderato:Identity:ClaimMappings:1:ClaimType", "groups"),
            ("Moderato:Identity:ClaimMappings:1:Value", "auditors"),
            ("Moderato:Identity:ClaimMappings:1:Role", "auditor"));
        using var phone = await app.SignedInBrowserAsync(jan);
        using var laptop = await app.SignedInBrowserAsync(jan);
        var before = await phone.PermissionsAsync();

        app.IdentityProvider.ChangeUser(jan with { Claims = Groups("auditors") });
        app.Time.Advance(TimeSpan.FromMinutes(16));

        Assert.Equal([IdentityApp.OpenAccounts, IdentityApp.ReadAccounts], before!.Order());
        Assert.Equal([IdentityApp.ReadAccounts], (await phone.PermissionsAsync())!);
        Assert.Equal([IdentityApp.ReadAccounts], (await laptop.PermissionsAsync())!);
        Assert.Equal([IdentityApp.ReadAccounts], (await phone.PermissionsAsync())!);
    }

    private static JsonObject Groups(string group) => new() { ["groups"] = new JsonArray(group) };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private Task<IdentityApp> StartAsync(params (string Key, string Value)[] settings)
    {
        var all = new Dictionary<string, string?>(IdentityApp.OpenSignIn);
        foreach (var (key, value) in settings)
            all[key] = value;
        return IdentityApp.StartAsync(
            settings: all,
            store: builder =>
            {
                builder.AddMessagingWithoutRelay();
                builder.AddIdentityModule(identity => identity.UseSqlServer(database.Database.ConnectionString));
            },
            isMultiTenant: false);
    }

    private static async Task<string?> SignInAsync(IdentityApp app, FakeOidcUser user)
    {
        using var browser = await app.SignedInBrowserAsync(user);
        return await SubjectAsync(browser);
    }

    private static async Task<string?> SubjectAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/bff/user");
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("sub").GetString();
    }

    private static async Task<T> InStoreAsync<T>(IdentityApp app, Func<IAppUserStore, ValueTask<T>> work)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<IAppUserStore>());
    }

    private static async Task<int> CountUsersAsync(IdentityApp app, string displayName)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Users.CountAsync(
            user => user.DisplayName == displayName,
            Cancel);
    }
}
