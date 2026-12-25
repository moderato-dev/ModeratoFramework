using System.Net;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Tests;

// Behind the address of a unit (RolesApp.Here): a district with a branch below it.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingTheUsersOfOneUnit(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Fact]
    public async Task The_page_of_a_unit_shows_the_users_of_that_unit_and_the_units_below_it()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("page-admin", roles: "admin");
        using var ofDistrict = await MemberAsync(app, admin, "page-district", "auditor", RolesApp.Unit);
        using var ofBranch = await MemberAsync(app, admin, "page-branch", "auditor", RolesApp.Branch);
        using var elsewhere = await app.SignInAsync("page-elsewhere");

        app.Here = RolesApp.Unit;
        var inDistrict = await admin.UsersAsync("page-");
        using var hidden = await admin.TryUserAsync(elsewhere.Id);
        app.Here = RolesApp.Branch;
        var inBranch = await admin.UsersAsync("page-");
        using var above = await admin.SwitchUserAsync(ofDistrict.Id, "disable");

        Assert.Equal(["page-branch", "page-district"], inDistrict);
        Assert.Equal(["page-branch"], inBranch);
        await hidden.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        await above.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
    }

    [Fact]
    public async Task An_admin_of_another_unit_has_no_users_on_this_page()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("other-admin", roles: "admin");
        using var ofDistrict = await MemberAsync(app, admin, "other-district-admin", "local-admin", RolesApp.Unit);
        using var ofBranch = await MemberAsync(app, admin, "other-branch", "auditor", RolesApp.Branch);

        app.Here = RolesApp.Branch;
        var access = await ofDistrict.UserAccessAsync();
        using var list = await ofDistrict.TryFindUsersAsync();
        app.Here = RolesApp.Unit;

        Assert.False(access.CanRead);
        await list.AssertStatusAsync(HttpStatusCode.Forbidden);
        Assert.Equal(["other-district-admin"], await ofDistrict.UsersAsync("other-"));
    }

    [Fact]
    public async Task An_admin_of_the_tenant_blocks_a_user_of_several_units_from_the_page_of_one()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("several-admin", roles: "admin");
        using var branchAdmin = await MemberAsync(app, admin, "several-branch", "unit-admin", RolesApp.Branch);
        using var user = await MemberAsync(app, admin, "several-user", "guest", RolesApp.Branch);
        using var _ = await admin.AssignAsync(user.Id, "guest", RolesApp.Unit);

        app.Here = RolesApp.Branch;
        using var refused = await branchAdmin.SwitchUserAsync(user.Id, "disable");
        using var disabled = await admin.SwitchUserAsync(user.Id, "disable");

        await refused.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.user-on-other-units");
        await disabled.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_right_on_one_unit_opens_no_other_user_and_no_role_of_the_tenant()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("rights-admin", roles: "admin");
        using var unitAdmin = await MemberAsync(app, admin, "rights-unit-admin", "everything", RolesApp.Branch);
        using var elsewhere = await app.SignInAsync("rights-elsewhere");
        var role = await admin.CreateAsync("Rights cashier");

        app.Here = RolesApp.Branch;
        using var sessions = await unitAdmin.TrySessionsAsync(elsewhere.Id);
        using var ended = await unitAdmin.EndSessionsAsync(elsewhere.Id);
        using var roles = await unitAdmin.TryUserAsync(elsewhere.Id, "/roles");
        using var deleted = await unitAdmin.DeleteAsync(role.Role);

        await sessions.AssertStatusAsync(HttpStatusCode.NotFound);
        await ended.AssertStatusAsync(HttpStatusCode.NotFound);
        await roles.AssertStatusAsync(HttpStatusCode.NotFound);
        await deleted.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private static async Task<RolesApp.RolesUser> MemberAsync(
        RolesApp app,
        RolesApp.RolesUser admin,
        string subject,
        string role,
        Guid unit)
    {
        var user = await app.SignInAsync(subject);
        using var assigned = await admin.AssignAsync(user.Id, role, unit);
        await assigned.AssertStatusAsync(HttpStatusCode.NoContent);
        await app.SignInAgainAsync(user);
        return user;
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(
        database.Database.ConnectionString,
        identity: identity => identity.AddRole("everything", RoleLevels.Unit, IdentityPermissions.All));
}
