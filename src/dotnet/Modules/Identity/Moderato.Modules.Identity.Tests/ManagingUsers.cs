using System.Net;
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

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(database.Database.ConnectionString);
}
