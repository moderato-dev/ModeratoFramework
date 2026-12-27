using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;

namespace ModeratoApp.Host.Roles;

// The users of the platform: the accounts of no organisation.
public sealed class PlatformRole : IStaticRole
{
    public static string Name => "platform";

    public static RoleLevels Levels => RoleLevels.App;

    public static IEnumerable<string> Permissions =>
    [
        .. TenantsPermissions.Platform,
        IdentityPermissions.UsersRead,
        IdentityPermissions.UsersDisable,
        IdentityPermissions.UsersEnable,
    ];
}
