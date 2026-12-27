using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Identity.Tests;

public sealed class DeclaringARoleInAClass
{
    [Fact]
    public async Task The_app_knows_its_name_levels_and_permissions()
    {
        await using var app = await IdentityApp.StartAsync(identity => identity.AddRole<ManagerRole>());

        var role = Assert.Single(
            app.Services.GetRequiredService<IStaticRoles>().All,
            role => role.Name == ManagerRole.Name);

        Assert.Equal(RoleLevels.Tenant | RoleLevels.Unit, role.Levels);
        Assert.Equal([IdentityApp.OpenAccounts, IdentityApp.ReadAccounts], role.Permissions);
    }

    [Fact]
    public async Task A_user_with_the_role_has_its_permissions()
    {
        await using var app = await IdentityApp.StartAsync(identity => identity.AddRole<ManagerRole>());
        await SigningInWithOpenIdConnect.AddUserAsync(app, "m-1", roles: [ManagerRole.Name]);
        using var browser = await app.SignedInBrowserAsync(new FakeOidcUser("m-1", "Manager"));

        var user = await SigningInAsAPersona.UserAsync(browser);

        Assert.Equal(
            [IdentityApp.OpenAccounts, IdentityApp.ReadAccounts],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    private sealed class ManagerRole : IStaticRole
    {
        public static string Name => "manager";

        public static RoleLevels Levels => RoleLevels.Tenant | RoleLevels.Unit;

        public static IEnumerable<string> Permissions => [IdentityApp.ReadAccounts, IdentityApp.OpenAccounts];
    }
}
