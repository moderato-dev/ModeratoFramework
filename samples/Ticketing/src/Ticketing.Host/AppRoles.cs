using Catalog.Application.Contracts;
using Catalog.Domain.Shared;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.AuthorizationServer;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Settings;
using Moderato.Modules.Tenants.Contracts;
using Payments.Application.Contracts;
using Payments.Domain.Shared;
using Reservations.Application.Contracts;
using Reservations.Domain.Shared;

namespace Ticketing.Host;

public static class AppRoles
{
    public const string Admin = "admin";
    public const string Platform = "platform";
    public const string Viewer = "viewer";
    public const string VenueAdmin = "venue-admin";

    private static readonly string[] AuditedModules =
        [CatalogNames.Module, ReservationsNames.Module, PaymentsNames.Module];

    public static ModeratoIdentityBuilder AddAppRoles(this ModeratoIdentityBuilder identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return identity
            .AddRole(
                Admin,
                RoleLevels.Tenant,
                [
                    .. CatalogPermissions.All,
                    ReservationsPermissions.Read,
                    ReservationsPermissions.OrdersManage,
                    ReservationsPermissions.DiscountsManage,
                    ReservationsPermissions.SettingsManageTenant,
                    .. PaymentsPermissions.All,
                    .. IdentityPermissions.All,
                    TenantsPermissions.ProfileRead,
                    TenantsPermissions.ProfileEdit,
                    .. AuthorizationServerPermissions.Tenant,
                    BffPermissions.SettingsManageTenant,
                    .. AuditedModules.SelectMany(
                        module => new[] { $"{module}.audit.read-changes", $"{module}.audit.read-views" }),
                    $"{SettingsModule.ModuleName}.audit.read-changes",
                    AuditPermissions.SecurityRead,
                ])
            // Given on one venue (and nowhere else): its members, roles and settings.
            .AddRole(
                VenueAdmin,
                RoleLevels.Unit,
                CatalogPermissions.Read,
                CatalogPermissions.VenuesManage,
                IdentityPermissions.UsersRead,
                IdentityPermissions.UsersInvite,
                IdentityPermissions.RolesRead,
                IdentityPermissions.RoleAssignmentsRead,
                IdentityPermissions.RoleAssignmentsAssign,
                IdentityPermissions.RoleAssignmentsRemove)
            .AddRole(Viewer, RoleLevels.Tenant, CatalogPermissions.Read, ReservationsPermissions.OrdersPlace)
            .AddRole(
                Platform,
                RoleLevels.App,
                [
                    .. TenantsPermissions.Platform,
                    .. AuthorizationServerPermissions.Platform,
                    ReservationsPermissions.SettingsManagePlatform,
                    IdentityPermissions.UsersRead,
                    IdentityPermissions.UsersDisable,
                    IdentityPermissions.UsersEnable,
                ]);
    }
}
