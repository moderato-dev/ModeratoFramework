using Moderato.AspNetCore.Identity;
using Moderato.Modules.Audit.Contracts;
#if (aiClients)
using Moderato.Modules.AuthorizationServer;
#endif
using Moderato.Modules.Identity;
using Moderato.Modules.Identity.Contracts;
#if (tenantDb)
using Moderato.Modules.Tenants.Contracts;
#endif

namespace ModeratoApp.Host.Roles;

public sealed class AdminRole : IStaticRole
{
    public static string Name => "admin";

    public static RoleLevels Levels => RoleLevels.Tenant;

    public static IEnumerable<string> Permissions =>
    [
        .. IdentityPermissions.All,
#if (tenantDb)
        // The name and contact of the own organisation; not for the platform role: it has no tenant.
        TenantsPermissions.ProfileRead,
        TenantsPermissions.ProfileEdit,
#endif
#if (aiClients)
        // Which AI products work as which user, and ending that. Choosing which may connect needs the settings module:
        // then AuthorizationServerPermissions.Tenant.
        AuthorizationServerPermissions.ConnectionsRead,
        AuthorizationServerPermissions.ConnectionsEnd,
#endif
        // The audit log: per module of the app also "<module>.audit.read-changes" and ".read-views".
        $"{IdentityModule.ModuleName}.audit.read-changes",
        AuditPermissions.SecurityRead,
    ];
}
