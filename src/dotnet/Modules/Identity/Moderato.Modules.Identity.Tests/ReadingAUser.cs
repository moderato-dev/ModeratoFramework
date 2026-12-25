using System.Net;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Units;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ReadingAUser(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Fact]
    public async Task An_app_without_units_still_tells_what_the_caller_may_do_with_users()
    {
        await using var app = await RolesApp.StartAsync(
            database.Database.ConnectionString,
            services: services => services.RemoveAll<IUnitContext>());
        using var admin = await app.SignInAsync("no-units-admin", roles: "admin");

        var access = await admin.UserAccessAsync();

        Assert.True(access.CanRead);
    }

    [Fact]
    public async Task The_page_of_an_external_user_says_who_it_is_and_how_they_sign_in()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("page-admin", roles: "admin");
        using var user = await app.SignInAsync("page-user");

        var read = await admin.UserAsync(user.Id);

        Assert.Equal(("page-user", true, false), (read.DisplayName, read.IsEnabled, read.IsOwnAccount));
        Assert.Equal((true, false, null), (read.IsExternal, read.HasPassword, read.UserName));
        var login = Assert.Single(read.Logins);
        Assert.Equal((BffDefaults.OpenIdConnectScheme, "https://idp.test"), (login.Scheme, login.Issuer));
        Assert.NotNull(read.LastSignInAt);
        Assert.True((await admin.UserAsync(admin.Id)).IsOwnAccount);
    }

    [Fact]
    public async Task A_user_of_another_tenant_does_not_exist()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("other-admin", roles: "admin");
        using var stranger = await app.SignInAsync("other-stranger", TestTenants.Globex);

        using var user = await admin.TryUserAsync(stranger.Id);
        using var permissions = await admin.TryUserAsync(stranger.Id, "/permissions");
        using var edited = await admin.EditUserAsync(stranger.Id, "Mine");
        using var password = await admin.SetOneTimePasswordAsync(stranger.Id);

        await user.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        await permissions.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        await edited.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        await password.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
    }

    [Fact]
    public async Task The_profile_and_password_of_an_external_user_belong_to_the_identity_provider()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("external-admin", roles: "admin");
        using var user = await app.SignInAsync("external-user");

        using var edited = await admin.EditUserAsync(user.Id, "Somebody else");
        using var password = await admin.SetOneTimePasswordAsync(user.Id);
        using var role = await admin.AssignAsync(user.Id, "teller");
        using var blocked = await admin.SwitchUserAsync(user.Id, "disable");

        await edited.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.profile-read-only");
        await password.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.no-local-account");
        await role.AssertStatusAsync(HttpStatusCode.NoContent);
        await blocked.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Every_permission_says_which_role_gives_it_and_on_which_level()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("source-admin", roles: "admin");
        using var user = await app.SignInAsync("source-user", roles: "teller");
        using var onUnit = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);

        var read = await admin.PermissionsAsync(user.Id);

        Assert.False(read.HasExternalRoles);
        Assert.Null(read.RolesSyncedAt);
        Assert.Equal(
            [("auditor", "North", true), ("teller", null, true)],
            read.Roles.Select(role => (role.Name, role.UnitName, role.CanRemove)));
        Assert.Equal([IdentityApp.OpenAccounts, IdentityApp.ReadAccounts], read.Permissions.Select(p => p.Permission));
        Assert.Equal(["teller"], read.Permissions[0].Sources.Select(source => source.RoleName));
        Assert.Equal(
            [("auditor", "North", false), ("teller", null, false)],
            read.Permissions[1].Sources.Select(source => (source.RoleName, source.UnitName, source.IsExternal)));
    }

    [Fact]
    public async Task A_default_role_is_a_normal_role_that_can_be_taken_away()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("default-admin", TestTenants.Globex, "admin");
        using var made = await admin.PostAsync(
            "teller",
            "default",
            new { confirmedUsers = await admin.PreviewDefaultAsync("teller") });
        using var user = await app.SignInAsync("default-user", TestTenants.Globex);

        var role = Assert.Single((await admin.PermissionsAsync(user.Id)).Roles);
        using var removed = await admin.RemoveAsync(user.Id, "teller");

        Assert.Equal(("teller", true, true), (role.Name, role.IsDefault, role.CanRemove));
        await removed.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Empty((await admin.PermissionsAsync(user.Id)).Roles);
    }

    [Fact]
    public async Task Only_roles_the_admin_may_give_or_take_away_are_offered()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("offer-admin", roles: "admin");
        using var helper = await app.SignInAsync("offer-helper", roles: "helper");
        using var user = await app.SignInAsync("offer-user", roles: "teller");

        var byAdmin = await admin.PermissionsAsync(user.Id);
        var byHelper = await helper.PermissionsAsync(user.Id);

        Assert.True(Assert.Single(byAdmin.Roles).CanRemove);
        Assert.False(Assert.Single(byHelper.Roles).CanRemove);
        Assert.Contains("admin", Everywhere(byAdmin));
        Assert.DoesNotContain("teller", Everywhere(byAdmin));   // has it already
        Assert.Contains("auditor", Everywhere(byHelper));
        Assert.DoesNotContain("admin", Everywhere(byHelper));   // may do more than the helper

        static IEnumerable<string> Everywhere(UserPermissionsResponse read) =>
            read.AssignableRoles.Where(role => role.IsAssignable).Select(role => role.Role);
    }

    [Fact]
    public async Task An_admin_of_a_unit_sees_and_gives_only_what_counts_there()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("branch-admin", roles: "admin");
        using var branchAdmin = await app.SignInAsync("branch-unit-admin");
        using var user = await app.SignInAsync("branch-user", roles: ["teller", "tenant-only"]);
        using var a = await admin.AssignAsync(branchAdmin.Id, "unit-admin", RolesApp.Branch);
        await app.SignInAgainAsync(branchAdmin);
        using var hidden = await branchAdmin.TryUserAsync(user.Id, "/permissions");
        using var b = await admin.AssignAsync(user.Id, "guest", RolesApp.Branch);
        using var c = await admin.AssignAsync(user.Id, "guest", RolesApp.Unit);
        using var d = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);

        var read = await branchAdmin.PermissionsAsync(user.Id);
        var units = await branchAdmin.UnitsForAsync("guest");

        await hidden.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        Assert.Equal(
            [("auditor", "North", false), ("guest", "Antwerp", true), ("teller", null, false)],
            read.Roles.Select(role => (role.Name, role.UnitName, role.CanRemove)));
        Assert.DoesNotContain(read.AssignableRoles, role => role.IsAssignable);
        Assert.Contains(read.AssignableRoles, role => role is { Role: "guest", IsAssignableToUnits: true });
        var unit = Assert.Single(units.Items);
        Assert.Equal((RolesApp.Branch, "Antwerp"), (unit.UnitId, unit.Name));
        Assert.Equal(["North"], unit.Above);
    }

    [Fact]
    public async Task Units_to_give_a_role_on_are_found_by_name()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("units-admin", roles: "admin");

        var all = await admin.UnitsForAsync("auditor");
        var found = await admin.UnitsForAsync("auditor", "nor");
        var none = await admin.UnitsForAsync("teller");

        Assert.Equal(["Antwerp", "North"], all.Items.Select(unit => unit.Name));
        Assert.Equal(["North"], found.Items.Select(unit => unit.Name));
        Assert.Empty(none.Items);
    }

    [Fact]
    public async Task The_open_sessions_can_be_asked_without_the_history()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("open-admin", roles: "admin");
        using var user = await app.SignInAsync("open-user");
        using var ended = await admin.EndSessionsAsync(user.Id);
        await app.SignInAgainAsync(user);

        Assert.Equal(2, (await admin.SessionsAsync(user.Id)).TotalItems);
        Assert.True(Assert.Single((await admin.SessionsAsync(user.Id, "?isOpen=true")).Items).IsOpen);
        Assert.False(Assert.Single((await admin.SessionsAsync(user.Id, "?isOpen=false")).Items).IsOpen);
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(database.Database.ConnectionString);
}
