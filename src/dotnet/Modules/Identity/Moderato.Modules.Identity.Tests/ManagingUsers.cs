using Moderato.Modules.Identity.Infrastructure.Database;
using System.Net;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingUsers(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Fact]
    public async Task A_tenant_admin_sees_the_users_of_the_own_tenant_only()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("list-admin", TestTenants.Acme, "admin");
        using var member = await app.SignInAsync("list-member");
        using var stranger = await app.SignInAsync("list-stranger", TestTenants.Globex);
        using var disabled = await admin.SwitchUserAsync(member.Id, "disable");

        Assert.Equal(["list-admin", "list-member"], await admin.UsersAsync("list-"));
        Assert.Equal(["list-member"], await admin.UsersAsync("list-", isEnabled: false));
        using var elsewhere = await admin.SwitchUserAsync(stranger.Id, "disable");
        await elsewhere.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
    }

    [Fact]
    public async Task Other_screens_get_the_names_of_the_users_of_the_tenant()
    {
        await using var app = await StartAsync();
        using var jos = await app.SignInAsync("names-jos");
        using var mia = await app.SignInAsync("names-mia");
        using var stranger = await app.SignInAsync("names-stranger", TestTenants.Globex);
        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));
        var names = scope.ServiceProvider.GetRequiredService<IUserNames>();

        var found = await names.FindAsync(
            [jos.Id.ToString(), stranger.Id.ToString(), "system"],
            TestContext.Current.CancellationToken);
        var searched = await names.SearchAsync("names-", 1, TestContext.Current.CancellationToken);

        Assert.Equal([new(jos.Id.ToString(), "names-jos")], found);
        Assert.Equal([new UserName(jos.Id.ToString(), "names-jos")], searched);
    }

    [Fact]
    public async Task A_user_without_a_name_is_named_by_the_email_address_else_the_user_name()
    {
        await using var app = await StartAsync();
        using var byEmail = await app.SignInAsync("label-email");
        using var byUserName = await app.SignInAsync("label-user");
        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
        await db.Users.Where(user => user.Id == byEmail.Id)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(user => user.DisplayName, "")
                    .SetProperty(user => user.Email, "ada@example.com"),
                TestContext.Current.CancellationToken);
        await db.Users.Where(user => user.Id == byUserName.Id)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(user => user.DisplayName, "")
                    .SetProperty(user => user.Email, (string?)null),
                TestContext.Current.CancellationToken);
        var names = scope.ServiceProvider.GetRequiredService<IUserNames>();

        var found = await names.FindAsync(
            [byEmail.Id.ToString(), byUserName.Id.ToString()],
            TestContext.Current.CancellationToken);
        var searched = await names.SearchAsync("", 10, TestContext.Current.CancellationToken);

        Assert.Equal("ada@example.com", found[byEmail.Id.ToString()]);
        Assert.Equal(
            await db.Users.Where(user => user.Id == byUserName.Id)
                .Select(user => user.UserName)
                .SingleAsync(TestContext.Current.CancellationToken),
            found[byUserName.Id.ToString()]);
        Assert.Equal(
            found.Values.Order(),
            searched.Where(user => found.ContainsKey(user.UserId)).Select(user => user.Name).Order());
    }

    [Fact]
    public async Task The_users_list_gives_the_user_name_for_a_user_without_a_display_name_and_email_address()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("unnamed-admin", TestTenants.Acme, "admin");
        using var bare = await app.SignInAsync("unnamed-user");
        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
        await db.Users.Where(user => user.Id == bare.Id)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(user => user.DisplayName, "")
                    .SetProperty(user => user.Email, (string?)null),
                TestContext.Current.CancellationToken);

        var item = (await admin.UserItemsAsync()).Single(user => user.AppUserId == bare.Id);

        Assert.Equal(
            await db.Users.Where(user => user.Id == bare.Id)
                .Select(user => user.UserName)
                .SingleAsync(TestContext.Current.CancellationToken),
            item.UserName);
        Assert.False(string.IsNullOrEmpty(item.UserName));
    }

    [Fact]
    public async Task A_disabled_user_is_out_at_once_until_enabled_again()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("switch-admin", TestTenants.Acme, "admin");
        using var user = await app.SignInAsync("switch-user");

        using var disabled = await admin.SwitchUserAsync(user.Id, "disable");
        var without = await user.MeAsync();
        using var enabled = await admin.SwitchUserAsync(user.Id, "enable");
        using var back = await app.SignInAsync("switch-user");

        await disabled.AssertStatusAsync(HttpStatusCode.NoContent);
        await enabled.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.Unauthorized, without);
        Assert.Equal((user.Id, HttpStatusCode.OK), (back.Id, await back.MeAsync()));
    }

    [Fact]
    public async Task Nobody_disables_a_user_with_permissions_they_do_not_have()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("held-admin", TestTenants.Acme, "admin");
        using var helper = await app.SignInAsync("held-helper", TestTenants.Acme, "helper");

        using var response = await helper.SwitchUserAsync(admin.Id, "disable");

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.permissions-not-held");
    }

    [Fact]
    public async Task The_users_are_filtered_on_role_and_last_sign_in()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("filter-admin", TestTenants.Acme, "admin");
        using var teller = await app.SignInAsync("filter-teller", TestTenants.Acme, "teller");
        using var old = await app.SignInAsync("filter-old");
        using var never = await app.SignInAsync("filter-never");
        var now = app.Services.GetRequiredService<TimeProvider>().GetUtcNow();
        await SetLastSignInAsync(old.Id, now.AddDays(-91));
        await SetLastSignInAsync(never.Id, null);

        Assert.Equal(["filter-teller"], await FindAsync(new { search = "filter-", role = "teller" }));
        Assert.Equal(
            ["filter-admin", "filter-teller"],
            await FindAsync(new { search = "filter-", lastSignIn = "In7Days" }));
        Assert.Equal(
            ["filter-never", "filter-old"],
            await FindAsync(new { search = "filter-", lastSignIn = "NotIn90Days" }));
        Assert.Equal(["filter-never"], await FindAsync(new { search = "filter-", lastSignIn = "Never" }));

        Task<string[]> FindAsync(object query) => admin.FindUsersAsync(query);
    }

    [Fact]
    public async Task The_users_are_sorted_and_paged_on_the_server()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("sort-a", TestTenants.Acme, "admin");
        using var b = await app.SignInAsync("sort-b");
        using var c = await app.SignInAsync("sort-c");
        var now = app.Services.GetRequiredService<TimeProvider>().GetUtcNow();
        await SetLastSignInAsync(admin.Id, now.AddDays(-2));
        await SetLastSignInAsync(b.Id, now.AddDays(-1));
        await SetLastSignInAsync(c.Id, null);

        Assert.Equal(
            ["sort-c", "sort-b", "sort-a"],
            await admin.FindUsersAsync(new { search = "sort-", direction = "Descending" }));
        Assert.Equal(
            ["sort-b", "sort-a", "sort-c"],
            await admin.FindUsersAsync(new { search = "sort-", sort = "LastSignIn", direction = "Descending" }));
        Assert.Equal(
            ["sort-c"],
            await admin.FindUsersAsync(new { search = "sort-", page = 2, pageSize = 2 }));
    }

    [Fact]
    public async Task Several_users_are_disabled_at_once_and_a_refused_one_does_not_stop_the_others()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("bulk-admin", TestTenants.Acme, "admin");
        using var one = await app.SignInAsync("bulk-one");
        using var two = await app.SignInAsync("bulk-two");
        using var stranger = await app.SignInAsync("bulk-stranger", TestTenants.Globex);

        var refused = await admin.SwitchUsersAsync("disable", admin.Id, one.Id, stranger.Id, two.Id);
        var disabled = await admin.UsersAsync("bulk-", isEnabled: false);
        var enabled = await admin.SwitchUsersAsync("enable", one.Id, two.Id);

        Assert.Equal(
            [(admin.Id, "identity.own-account"), (stranger.Id, "identity.user-not-found")],
            refused);
        Assert.Equal(["bulk-one", "bulk-two"], disabled);
        Assert.Empty(enabled);
        Assert.Empty(await admin.UsersAsync("bulk-", isEnabled: false));
    }

    [Fact]
    public async Task Who_may_not_see_users_hears_so_without_an_error()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("access-admin", TestTenants.Acme, "admin");
        using var user = await app.SignInAsync("access-user");

        var all = await admin.UserAccessAsync();
        var none = await user.UserAccessAsync();
        using var refused = await user.TryFindUsersAsync();

        Assert.Equal((true, true, true), (all.CanRead, all.CanDisable, all.CanEnable));
        Assert.Contains(all.Roles, role => role.Role == "teller");
        Assert.Equal((false, false, false), (none.CanRead, none.CanDisable, none.CanEnable));
        Assert.Empty(none.Roles);
        await refused.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Disabling_is_recorded_without_personal_data()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("record-admin", TestTenants.Acme, "admin");
        using var user = await app.SignInAsync("record-user");

        using var disabled = await admin.SwitchUserAsync(user.Id, "disable");

        var records = (await database.Database.ReadOutboxAsync(
            "identity",
            "identity.audit-recorded.v1",
            TestContext.Current.CancellationToken)).Where(record =>
                record.Body.GetProperty("entityType").GetString() == "user"
                && record.Body.GetProperty("entityId").GetString() == user.Id.ToString()).ToList();
        var change = Assert.Single(
            records,
            record => record.Body.GetProperty("scopeKey").GetString() == "audit.identity.user-disabled");
        Assert.Equal(admin.Id.ToString(), change.Body.GetProperty("userId").GetString());
        Assert.All(
            records,
            record => Assert.DoesNotContain("record-user", record.Body.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_tenant_admin_role_cannot_be_switched_off_in_a_tenant()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("off-admin", TestTenants.Acme, "admin");

        using var response = await admin.PostAsync("admin", "disable");

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.last-tenant-admin");
    }

    private async Task SetLastSignInAsync(Guid user, DateTimeOffset? at)
    {
        await using var connection = new SqlConnection(database.Database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "UPDATE [identity].[AspNetUsers] SET [LastSignInAt] = @at WHERE [Id] = @id",
            connection);
        command.Parameters.AddWithValue("@id", user);
        command.Parameters.AddWithValue("@at", at is { } moment ? moment : DBNull.Value);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(database.Database.ConnectionString);
}
