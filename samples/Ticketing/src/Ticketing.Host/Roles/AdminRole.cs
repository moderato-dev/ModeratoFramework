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

namespace Ticketing.Host.Roles;

public sealed class AdminRole : IStaticRole
{
    private static readonly string[] AuditedModules =
        [CatalogNames.Module, ReservationsNames.Module, PaymentsNames.Module];

    public static string Name => "admin";

    public static RoleLevels Levels => RoleLevels.Tenant;

    public static IEnumerable<string> Permissions =>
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
    ];
}
