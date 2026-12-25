using Moderato.AspNetCore.Identity;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Identity;
using Moderato.Modules.Identity.Contracts;
#if (tenantDb)
using Moderato.Modules.Tenants.Contracts;
#endif

namespace ModeratoApp.Host;

// Who gets which role is managed in the app. The permissions of the app's modules: here, or per environment in
// Moderato:Identity:RolePermissions.
public static class AppRoles
{
    public const string Admin = "admin";
    public const string Viewer = "viewer";
#if (tenantDb)
    public const string Platform = "platform";
#endif

    public static ModeratoIdentityBuilder AddAppRoles(this ModeratoIdentityBuilder identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return identity
            .AddRole(
                Admin,
                RoleLevels.Tenant,
                [
                    .. IdentityPermissions.All,
#if (tenantDb)
                    // The name and contact of the own organisation; not the platform role, which has no tenant of its own.
                    TenantsPermissions.ProfileRead,
                    TenantsPermissions.ProfileEdit,
#endif
                    // The audit log: per module of the app also "<module>.audit.read-changes" and ".read-views".
                    $"{IdentityModule.ModuleName}.audit.read-changes",
                    AuditPermissions.SecurityRead,
                ])
#if (tenantDb)
            // The users of the platform: the accounts of no organisation.
            .AddRole(
                Platform,
                RoleLevels.App,
                [
                    .. TenantsPermissions.Platform,
                    IdentityPermissions.UsersRead,
                    IdentityPermissions.UsersDisable,
                    IdentityPermissions.UsersEnable,
                ])
#endif
            .AddRole(Viewer, RoleLevels.Tenant);
    }
}
