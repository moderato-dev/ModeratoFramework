using System.Net;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class UsingRolesOnUnits(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Theory]
    [InlineData("auditor", true)]
    [InlineData("guest", false)]
    public async Task A_role_counts_for_the_units_below_unless_it_opts_out(string role, bool isInherited)
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync($"below-admin-{role}", roles: "admin");
        using var user = await app.SignInAsync($"below-user-{role}");

        using var assigned = await admin.AssignAsync(user.Id, role, RolesApp.Unit);
        await app.SignInAgainAsync(user);

        await assigned.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.True((await user.AccessAsync(RolesApp.Unit)).IsOnUnit);
        Assert.Equal(isInherited, (await user.AccessAsync(RolesApp.Branch)).IsOnUnit);
        Assert.Equal(
            isInherited ? [RolesApp.Unit, RolesApp.Branch] : [RolesApp.Unit],
            await user.VisibleUnitsAsync());
        Assert.Equal(isInherited, (await admin.GetAsync(role)).IsInherited);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData(IdentityApp.OpenAccounts, false)]
    [InlineData(IdentityApp.ReadAccounts, true)]
    public async Task An_application_uses_a_role_on_a_unit_within_its_own_permissions_only(string limit, bool isHeld)
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("limit-admin", roles: "admin");
        using var user = await app.SignInAsync("limit-user");
        using var _ = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);

        Assert.Equal(isHeld, await app.HasOnUnitWithinAsync(user.Id, limit));
    }

    [Fact]
    public async Task An_admin_of_a_unit_gives_and_takes_roles_there_and_below_only()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("give-admin", roles: "admin");
        using var branchAdmin = await app.SignInAsync("give-branch-admin");
        using var user = await app.SignInAsync("give-user");
        using var _ = await admin.AssignAsync(branchAdmin.Id, "unit-admin", RolesApp.Branch);
        await app.SignInAgainAsync(branchAdmin);

        using var here = await branchAdmin.AssignAsync(user.Id, "guest", RolesApp.Branch);
        using var above = await branchAdmin.AssignAsync(user.Id, "guest", RolesApp.Unit);
        using var tenantWide = await branchAdmin.AssignAsync(user.Id, "auditor");
        using var removed = await branchAdmin.RemoveAsync(user.Id, "guest", RolesApp.Branch);

        await here.AssertStatusAsync(HttpStatusCode.NoContent);
        await above.AssertStatusAsync(HttpStatusCode.Forbidden);
        await tenantWide.AssertStatusAsync(HttpStatusCode.Forbidden);
        await removed.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Empty(await admin.RolesOfAsync(user.Id));
    }

    [Fact]
    public async Task An_admin_for_one_level_gives_no_role_that_counts_below_it()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("local-tenant-admin", roles: "admin");
        using var localAdmin = await app.SignInAsync("local-admin");
        using var user = await app.SignInAsync("local-user");
        using var _ = await admin.AssignAsync(localAdmin.Id, "local-admin", RolesApp.Unit);
        await app.SignInAgainAsync(localAdmin);

        using var guest = await localAdmin.AssignAsync(user.Id, "guest", RolesApp.Unit);
        using var counting = await localAdmin.AssignAsync(user.Id, "auditor", RolesApp.Unit);

        await guest.AssertStatusAsync(HttpStatusCode.NoContent);
        await counting.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.permissions-not-held");
    }

    [Fact]
    public async Task The_members_of_a_unit_are_those_with_a_role_that_counts_there()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("members-admin", roles: "admin");
        using var onDistrict = await app.SignInAsync("members-district");
        using var onDistrictOnly = await app.SignInAsync("members-district-only");
        using var onBranch = await app.SignInAsync("members-branch");
        using var a = await admin.AssignAsync(onDistrict.Id, "auditor", RolesApp.Unit);
        using var b = await admin.AssignAsync(onDistrictOnly.Id, "guest", RolesApp.Unit);
        using var c = await admin.AssignAsync(onBranch.Id, "unit-admin", RolesApp.Branch);
        await app.SignInAgainAsync(onBranch);
        Guid[] users = [admin.Id, onDistrict.Id, onDistrictOnly.Id, onBranch.Id];

        var district = await admin.MembersAsync(RolesApp.Unit);
        var branch = await onBranch.MembersAsync(RolesApp.Branch);
        using var refused = await onBranch.TryMembersAsync(RolesApp.Unit);
        using var unknown = await admin.TryMembersAsync(Guid.NewGuid());

        Assert.Equal(
            [onDistrict.Id, onDistrictOnly.Id],
            district.Items.Select(member => member.UserId).Where(users.Contains));
        Assert.Equal(
            [(onBranch.Id, RolesApp.Branch), (onDistrict.Id, RolesApp.Unit)],
            branch.Items.Where(member => users.Contains(member.UserId))
                .Select(member => (member.UserId, Assert.Single(member.Roles).UnitId!.Value)));
        await refused.AssertStatusAsync(HttpStatusCode.Forbidden);
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "units.not-found");
    }

    [Fact]
    public async Task An_admin_of_a_unit_sees_and_disables_the_users_of_that_unit_and_below_only()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("own-unit-admin", roles: "admin");
        using var branchAdmin = await app.SignInAsync("own-unit-branch-admin");
        using var here = await app.SignInAsync("own-unit-here");
        using var both = await app.SignInAsync("own-unit-both");
        using var above = await app.SignInAsync("own-unit-above");
        using var nowhere = await app.SignInAsync("own-unit-nowhere", roles: "teller");
        using var a = await admin.AssignAsync(branchAdmin.Id, "unit-admin", RolesApp.Branch);
        await app.SignInAgainAsync(branchAdmin);
        using var b = await admin.AssignAsync(here.Id, "guest", RolesApp.Branch);
        using var c = await admin.AssignAsync(both.Id, "guest", RolesApp.Branch);
        using var d = await admin.AssignAsync(both.Id, "guest", RolesApp.Unit);
        using var e = await admin.AssignAsync(above.Id, "guest", RolesApp.Unit);
        await app.SignInAgainAsync(branchAdmin);

        var seen = await branchAdmin.UsersAsync("own-unit-");
        var access = await branchAdmin.UserAccessAsync();
        var refused = await branchAdmin.SwitchUsersAsync("disable", here.Id, both.Id, above.Id, nowhere.Id);

        Assert.Equal(["own-unit-both", "own-unit-branch-admin", "own-unit-here"], seen);
        Assert.Equal((true, true), (access.CanRead, access.CanDisable));
        Assert.DoesNotContain(access.Roles, role => role.Role == "teller");
        Assert.Equal(
            [
                (both.Id, "identity.user-on-other-units"),
                (above.Id, "identity.user-not-found"),
                (nowhere.Id, "identity.user-not-found"),
            ],
            refused);
        Assert.Equal(["own-unit-here"], await admin.UsersAsync("own-unit-", isEnabled: false));
    }

    [Fact]
    public async Task The_access_of_an_admin_of_a_unit_counts_for_the_unit_of_the_address_only()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("address-admin", roles: "admin");
        using var branchAdmin = await app.SignInAsync("address-branch-admin");
        using var _ = await admin.AssignAsync(branchAdmin.Id, "unit-admin", RolesApp.Branch);
        await app.SignInAgainAsync(branchAdmin);

        var onTheBranch = await branchAdmin.UserAccessAtAsync(RolesApp.Branch);
        var onTheDistrict = await branchAdmin.UserAccessAtAsync(RolesApp.Unit);
        var ofTheTenant = await admin.UserAccessAtAsync(RolesApp.Unit);

        Assert.True(onTheBranch.CanRead);
        Assert.False(onTheDistrict.CanRead);
        Assert.True(ofTheTenant.CanRead);
    }

    [Fact]
    public async Task A_role_for_the_tenant_level_only_does_not_show_the_members_of_a_unit()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("tenant-only-admin", roles: "admin");
        using var user = await app.SignInAsync("tenant-only-user", roles: "tenant-only");

        using var members = await user.TryMembersAsync(RolesApp.Unit);
        var ownRoles = await user.RolesOfAsync(user.Id);
        using var _ = await admin.AssignAsync(user.Id, "unit-admin", RolesApp.Branch);
        await app.SignInAgainAsync(user);
        using var onUnit = await user.TryMembersAsync(RolesApp.Branch);

        await members.AssertStatusAsync(HttpStatusCode.Forbidden);
        Assert.Equal(["tenant-only"], ownRoles);
        await onUnit.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Own_roles_stop_at_their_level_when_the_app_says_so()
    {
        await using var app = await RolesApp.StartAsync(
            database.Database.ConnectionString,
            roles: roles => roles.AllowOwnRoles(RoleLevels.Unit | RoleLevels.ThisLevelOnly));
        using var admin = await app.SignInAsync("own-admin", roles: "admin");
        using var user = await app.SignInAsync("own-user");
        var own = await admin.CreateAsync("Desk", IdentityApp.ReadAccounts);

        using var assigned = await admin.AssignAsync(user.Id, own.Role, RolesApp.Unit);
        await app.SignInAgainAsync(user);

        Assert.False(own.IsInherited);
        Assert.Equal([RolesApp.Unit], await user.VisibleUnitsAsync());
    }

    [Fact]
    public async Task Disabling_a_user_with_a_role_on_a_unit_needs_its_permissions_on_that_unit()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("disable-admin", roles: "admin");
        using var support = await app.SignInAsync("disable-support");
        using var user = await app.SignInAsync("disable-user");
        var own = await admin.CreateAsync("Support", IdentityPermissions.UsersDisable);
        using var a = await admin.AssignAsync(support.Id, own.Role);
        await app.SignInAgainAsync(support);
        using var b = await admin.AssignAsync(user.Id, "guest", RolesApp.Unit);

        using var refused = await support.SwitchUserAsync(user.Id, "disable");
        using var c = await admin.AssignAsync(support.Id, "guest", RolesApp.Unit);
        await app.SignInAgainAsync(support);
        using var disabled = await support.SwitchUserAsync(user.Id, "disable");

        await refused.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.permissions-not-held");
        await disabled.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(database.Database.ConnectionString);
}
