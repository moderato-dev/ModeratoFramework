using System.Net;

namespace Moderato.Modules.Identity.Tests;

// Without tenants: the same roles, app-wide.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingStaticRoles(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    [Fact]
    public async Task A_static_role_that_is_switched_off_grants_nothing_until_it_is_on_again()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("off-admin", tenant: null, "admin");
        using var user = await app.SignInAsync("off-user", tenant: null, "teller");
        var before = await user.MayOpenAccountsAsync();

        using var disabled = await admin.PostAsync("teller", "disable");
        var off = await user.MayOpenAccountsAsync();
        using var refused = await admin.AssignAsync(admin.Id, "teller");
        using var enabled = await admin.PostAsync("teller", "enable");

        Assert.Equal((true, false, true), (before, off, await user.MayOpenAccountsAsync()));
        await refused.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.role-disabled");
        Assert.Equal(["teller"], await admin.RolesOfAsync(user.Id));
    }

    [Fact]
    public async Task An_app_without_own_roles_has_no_way_to_make_or_copy_one()
    {
        await using var app = await StartAsync(hasOwnRoles: false);
        using var admin = await app.SignInAsync("static-admin", tenant: null, "admin");

        using var created = await admin.TryCreateAsync("Own");
        using var copied = await admin.TryCopyAsync("teller", "Own");
        var list = await admin.ListAsync();

        Assert.Equal(HttpStatusCode.MethodNotAllowed, created.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, copied.StatusCode);
        Assert.False(list.HasOwnRoles);
        Assert.Superset(
            new HashSet<string> { "admin", "auditor", "helper", "operator", "teller" },
            list.Roles.Select(role => role.Name).ToHashSet());
        Assert.All(list.Roles, role => Assert.True(role.IsStatic));
    }

    [Fact]
    public async Task Without_the_permission_nobody_manages_roles()
    {
        await using var app = await StartAsync();
        using var user = await app.SignInAsync("forbidden", tenant: null, "teller");

        using var created = await user.TryCreateAsync("Mine");
        using var assigned = await user.AssignAsync(user.Id, "admin");

        Assert.Equal(HttpStatusCode.Forbidden, created.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, assigned.StatusCode);
    }

    private Task<RolesApp> StartAsync(bool hasOwnRoles = true) => RolesApp.StartAsync(
        database.Database.ConnectionString,
        hasTenants: false,
        hasOwnRoles: hasOwnRoles);
}
