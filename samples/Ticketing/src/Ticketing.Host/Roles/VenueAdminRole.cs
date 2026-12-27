using Catalog.Application.Contracts;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;

namespace Ticketing.Host.Roles;

// Given on one venue (and nowhere else): its members, roles and settings.
public sealed class VenueAdminRole : IStaticRole
{
    public static string Name => "venue-admin";

    public static RoleLevels Levels => RoleLevels.Unit;

    public static IEnumerable<string> Permissions =>
    [
        CatalogPermissions.Read,
        CatalogPermissions.VenuesManage,
        IdentityPermissions.UsersRead,
        IdentityPermissions.UsersInvite,
        IdentityPermissions.RolesRead,
        IdentityPermissions.RoleAssignmentsRead,
        IdentityPermissions.RoleAssignmentsAssign,
        IdentityPermissions.RoleAssignmentsRemove,
    ];
}
