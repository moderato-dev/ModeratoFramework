using Moderato.AspNetCore.Identity;
using Moderato.Modules.AuthorizationServer;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Reservations.Application.Contracts;

namespace Ticketing.Host.Roles;

public sealed class PlatformRole : IStaticRole
{
    public static string Name => "platform";

    public static RoleLevels Levels => RoleLevels.App;

    public static IEnumerable<string> Permissions =>
    [
        .. TenantsPermissions.Platform,
        .. AuthorizationServerPermissions.Platform,
        ReservationsPermissions.SettingsManagePlatform,
        IdentityPermissions.UsersRead,
        IdentityPermissions.UsersDisable,
        IdentityPermissions.UsersEnable,
    ];
}
