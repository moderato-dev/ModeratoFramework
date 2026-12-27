using Moderato.Modules.Identity.Infrastructure.Database;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class PublishingAppUserEvents(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    private const string Created = "identity.app-user-created.v1";
    private const string LoginAdded = "identity.login-added.v1";
    private const string LoginRemoved = "identity.login-removed.v1";
    private const string RolesChanged = "identity.app-user-roles-changed.v1";

    private static readonly Dictionary<string, string[]> RoleMap = new()
    {
        ["bank-teller"] = ["teller"],
        ["bank-auditor"] = ["auditor"],
    };

    [Fact]
    public async Task The_first_sign_in_publishes_the_user_its_login_and_its_roles()
    {
        await using var app = await StartAsync();

        var id = await SignInAsync(app, "first", "bank-teller");

        var events = await EventsAsync(id);
        Assert.Equal([Created, LoginAdded, RolesChanged], events.Select(message => message.Type));
        Assert.Equal(
            IdentityApp.OidcLoginProvider(app),
            events[1].Body.GetProperty("loginProvider").GetString());
        Assert.Equal(["teller"], Roles(events[2]));
    }

    [Fact]
    public async Task A_changed_role_claim_at_the_next_sign_in_publishes_the_new_roles_once()
    {
        await using var app = await StartAsync();
        var id = await SignInAsync(app, "changed", "bank-teller");
        var before = (await EventsAsync(id)).Count;

        await SignInAsync(app, "changed", "bank-auditor");
        await SignInAsync(app, "changed", "bank-auditor");

        var added = (await EventsAsync(id)).Skip(before).ToList();
        Assert.Equal(["auditor"], Roles(Assert.Single(added)));
        Assert.Equal(["auditor"], (await FindAsync(app, id))!.Roles);
    }

    [Fact]
    public async Task Roles_copied_at_a_sign_in_are_recorded_once_as_a_security_event_of_the_web_channel()
    {
        await using var app = await StartAsync();

        var id = await SignInAsync(app, "audited", "bank-teller");
        await SignInAsync(app, "audited", "bank-teller");

        var record = Assert.Single(
            await database.Database.ReadOutboxAsync("identity", "identity.audit-recorded.v1", Cancel),
            message => message.Body.GetProperty("entityId").GetString() == id
                && message.Body.GetProperty("scopeKey").GetString() == SecurityEventKeys.RolesChanged);
        Assert.Equal("web", record.Body.GetProperty("channel").GetString());
    }

    [Fact]
    public async Task An_unchanged_role_claim_at_the_next_sign_in_publishes_nothing()
    {
        await using var app = await StartAsync();
        var id = await SignInAsync(app, "unchanged", "bank-teller");
        var before = (await EventsAsync(id)).Count;

        await SignInAsync(app, "unchanged", "bank-teller");

        Assert.Equal(before, (await EventsAsync(id)).Count);
    }

    [Fact]
    public async Task Parallel_changes_to_the_same_roles_publish_them_once()
    {
        await using var app = await StartAsync();
        var id = await SignInAsync(app, "parallel");

        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(
                AppUserId.Parse(id, null),
                ["teller"],
                Cancel);
        }));

        Assert.Single(await EventsAsync(id), message => message.Type == RolesChanged);
    }

    [Fact]
    public async Task A_change_that_is_rolled_back_publishes_nothing()
    {
        await using var app = await StartAsync();
        var id = await SignInAsync(app, "rollback", "bank-teller");
        var before = (await EventsAsync(id)).Count;

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(Cancel);
            await scope.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(
                AppUserId.Parse(id, null),
                ["auditor"],
                Cancel);
            await transaction.RollbackAsync(Cancel);
        }

        Assert.Equal(before, (await EventsAsync(id)).Count);
        Assert.Equal(["teller"], (await FindAsync(app, id))!.Roles);
    }

    [Fact]
    public async Task A_user_that_is_not_created_because_the_login_is_taken_publishes_nothing()
    {
        await using var app = await StartAsync();
        await SignInAsync(app, "taken");
        var second = new AppUser(AppUserId.New(app.Time), "Second") { Roles = ["teller"] };

        await using (var scope = app.Services.CreateAsyncScope())
            Assert.False(await scope.ServiceProvider.GetRequiredService<IAppUserStore>().CreateAsync(
                second,
                new UserLoginInfo(IdentityApp.OidcLoginProvider(app), "taken", null),
                Cancel));

        Assert.Empty(await EventsAsync(second.Id.ToString()));
    }

    [Fact]
    public async Task Logins_changed_with_the_user_manager_publish_too()
    {
        await using var app = await StartAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var user = new IdentityModuleUser("native@contoso.test");

        Assert.True((await users.CreateAsync(user)).Succeeded);
        Assert.True((await users.AddLoginAsync(user, new("windows", "S-1-5-21-9", "Windows"))).Succeeded);
        Assert.True((await users.RemoveLoginAsync(user, "windows", "S-1-5-21-9")).Succeeded);

        var events = await EventsAsync(user.Id.ToString());
        Assert.Equal([Created, LoginAdded, LoginRemoved], events.Select(message => message.Type));
        Assert.Equal("windows", events[2].Body.GetProperty("loginProvider").GetString());
    }

    [Fact]
    public async Task A_save_that_is_retried_after_a_conflict_publishes_once()
    {
        await using var app = await StartAsync();
        var id = await SignInAsync(app, "conflict");
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var user = (await users.FindByIdAsync(id))!;
        await using (var other = app.Services.CreateAsyncScope())
            await other.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(
                AppUserId.Parse(id, null),
                ["teller"],
                Cancel);

        Assert.False((await users.AddLoginAsync(user, new("windows", "S-1-5-21-8", "Windows"))).Succeeded);
        var entry = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Entry(user);
        user.ConcurrencyStamp = (await entry.GetDatabaseValuesAsync(Cancel))!.GetValue<string>(
            nameof(IdentityModuleUser.ConcurrencyStamp));
        Assert.True((await users.UpdateAsync(user)).Succeeded);

        Assert.Single(
            await EventsAsync(id),
            message => message.Type == LoginAdded
                && message.Body.GetProperty("loginProvider").GetString() == "windows");
    }

    [Fact]
    public async Task With_users_managed_by_the_provider_the_app_stores_the_user_and_has_no_management_endpoints()
    {
        await using var app = await StartAsync();

        var id = await SignInAsync(app, "stored", "bank-teller");

        Assert.Equal("stored", (await FindAsync(app, id))!.DisplayName);
        var routes = app.Services.GetServices<EndpointDataSource>().SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().Select(endpoint => endpoint.RoutePattern.RawText!).ToList();
        Assert.NotEmpty(routes);
        Assert.All(routes, route => Assert.True(
            route.StartsWith("/bff/", StringComparison.Ordinal) || route is "/me" or "/accounts",
            route));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        identity => identity.UseProviderManagedUsers(RoleMap),
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.AddIdentityModule(identity => identity.UseSqlServer(database.Database.ConnectionString));
        },
        isMultiTenant: false);

    private static async Task<string> SignInAsync(IdentityApp app, string subject, params string[] roles)
    {
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser(subject, subject) { Roles = roles });
        using var response = await browser.FetchAsync("/bff/user");
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("sub").GetString()!;
    }

    private static async Task<AppUser?> FindAsync(IdentityApp app, string id)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAppUserStore>().FindByIdAsync(
            AppUserId.Parse(id, null),
            Cancel);
    }

    // The outbox also holds the audit records of the sign-ins: those have no app user ID.
    private async Task<List<OutboxMessageRow>> EventsAsync(string id) =>
        [
            .. (await database.Database.ReadOutboxAsync("identity", cancellationToken: Cancel)).Where(
                message => message.Body.TryGetProperty("appUserId", out var user) && user.GetString() == id)
        ];

    private static IEnumerable<string?> Roles(OutboxMessageRow message) =>
        message.Body.GetProperty("roles").EnumerateArray().Select(role => role.GetString());
}
