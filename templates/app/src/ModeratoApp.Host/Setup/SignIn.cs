#if (appUsers)
using ModeratoApp.Host.Roles;
#endif
#if (bff)
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Bff.SqlServer;
#endif
#if (authNone)
using Moderato.AspNetCore.Endpoints;
#endif
#if (appUsers)
using Moderato.AspNetCore.Identity;
#endif
#if (aiClients)
using Moderato.AspNetCore.Mcp;
#endif
#if (bearer)
using Moderato.Hosting;
#endif
#if (aiClients)
using Moderato.Modules.AuthorizationServer;
#endif
#if (authLocal || appUsers)
using Moderato.Modules.Identity;
#endif
#if (authLocal)
using Moderato.Modules.Identity.Infrastructure;
#endif
#if (tenantDb)
using Moderato.Modules.Tenants;
#endif
#if (authLocal)
using Moderato.ServiceDefaults;
#endif

namespace ModeratoApp.Host.Setup;

public static class SignIn
{
    public static IHostApplicationBuilder AddSignIn(this IHostApplicationBuilder builder)
    {
#if (tenantDb)
        builder.AddTenantsModule(tenants => tenants
            .UseSqlServerConnectionString(
                HostSettings.TenantsConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName)
            .CreatedByPlatformAdmins()
            .ReserveOldSlugs());
#endif
#if (bff)
        builder.AddModeratoBff();
        // Server-side session (ADR-0047) in bff.Sessions (the Migrator creates it), in every environment: without it
        // Development and Testing would use memory.
        builder.AddModeratoBffSqlServerSessionStore(HostSettings.DefaultConnectionStringName);
#if (authWindows)
        // Negotiate needs HTTP/1.1 on Kestrel (over TLS it prefers HTTP/2): Kestrel:EndpointDefaults:Protocols = Http1.
        builder.AddModeratoBffWindowsSignIn();
#endif
#if (authLocal)
        // The pepper of the stored passwords: without it nobody can sign in, so back it up.
        // Development generates it; elsewhere AddIdentityModule requires a pepper, of any version (v1 may be gone).
        if (builder.Environment.IsDevelopment())
            builder.AddModeratoSharedSecret(IdentityModuleBuilder.PasswordPepperKey);

        builder.AddIdentityModule(identity => identity
            .UseSqlServerConnectionString(
                HostSettings.IdentityConnectionStringName,
#if (singleTenant)
                fallbackName: HostSettings.DefaultConnectionStringName)
            .ManageUsers());
#elseif (tenantDb)
                fallbackName: HostSettings.DefaultConnectionStringName)
            .UseUsersPerTenant()
            .ManageUsers());
#else
                fallbackName: HostSettings.DefaultConnectionStringName)
            .UseUsersPerTenant());
#endif
        builder.AddModeratoBffLocalSignIn<IdentityModuleUser>();
#endif
#if (appUsers)
        builder.AddIdentityModule(identity => identity
            .UseSqlServerConnectionString(
                HostSettings.IdentityConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName)
            .UseUsersPerTenant()
            // Admins of a tenant make their own roles: add .AllowOwnRoles(RoleLevels.Tenant).
            .ManageRoles(roles => roles.UseTenantAdminRole(AdminRole.Name)));
        builder.AddModeratoIdentity(identity => identity
            // Only the roles the app cannot do without; permissions also in Moderato:Identity:RolePermissions.
            .AddRole<AdminRole>()
#if (tenantDb)
            .AddRole<PlatformRole>()
#endif
            .AddRole<ViewerRole>()
            // Refuse: tell the person to sign in the way they did before. CodeByMail or OldSignIn links the new login
            // after proof; those need AddLoginLinks() (package Moderato.Modules.Identity.AccountMail) and mail.
            .WhenEmailIsKnown(BffDefaults.OpenIdConnectScheme, KnownEmailLinking.Refuse));
#endif
#if (aiClients)
        // AI clients (Claude, Codex) use the app as one of its users, who gives consent on the sign-in pages.
        builder.AddAuthorizationServerModule(server => server
            .UseSqlServerConnectionString(
                HostSettings.AuthorizationServerConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName)
            // Without a group a call has no permissions; one line per choice of the user:
            // .AddPermissionGroup("read", OrdersPermissions.Read)
            .UseMcpClients(mcp =>
            {
                mcp.Policy = McpClientPolicy.VerifiedOnly;
                mcp.VerifiedClients = [KnownMcpClients.ClaudeCode, KnownMcpClients.Claude, KnownMcpClients.Codex];
            })
            .UseConsentMemory(ConsentMemory.AlwaysAsk)
            // With notifications in the app: NewConnectionNotice.Notification.
            .UseNewConnectionNotice(NewConnectionNotice.None));
        builder.AddModeratoMcp();
#endif
#endif
#if (bearer)
        builder.AddModeratoBearer();
#endif
#if (authNone)
        // A scheme that never signs in: an endpoint requiring authorization answers 401 (ADR-0036).
        builder.Services.AddModeratoNoSignIn();
#endif
        return builder;
    }
}
