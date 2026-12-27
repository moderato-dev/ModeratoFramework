using Catalog.Application.Contracts;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Mcp;
using Moderato.Modules.AuthorizationServer;
using Moderato.Modules.Identity;
using Moderato.Modules.Identity.AccountMail;
using Moderato.Modules.Tenants;
using Ticketing.Host.Roles;

namespace Ticketing.Host.Setup;

public static class SignIn
{
    public static IHostApplicationBuilder AddSignIn(this IHostApplicationBuilder builder)
    {
        builder.AddModeratoBff();
        // The app itself asks nothing extra; an organisation may ask a second step of its roles.
        builder.AddModeratoSignInRequirements(requirements => requirements.LetTenantsRequireMore());
        builder.AddTenantsModule(tenants => tenants
            .UseSqlServerConnectionString(
                HostSettings.TenantsConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName)
            .CreatedByPlatformAdmins()
            .ReserveOldSlugs());
        builder.AddIdentityModule(identity => identity
            .UseSqlServerConnectionString(
                HostSettings.IdentityConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName)
            .UseUsersPerTenant()
            .AddAccountPage()
            .ManageRoles(roles => roles
                .UseTenantAdminRole(AdminRole.Name)
                .AllowOwnRoles(RoleLevels.Tenant))
            .AddInvitations(InvitationAcceptance.OnlyInvitedAddress)
            .AddLoginLinks());
        builder.AddModeratoIdentity(identity => identity
            .AddRole<AdminRole>()
            .AddRole<PlatformRole>()
            .AddRole<VenueAdminRole>()
            .AddRole<ViewerRole>()
            .WhenEmailIsKnown(BffDefaults.OpenIdConnectScheme, KnownEmailLinking.CodeByMail));
        // AI clients (Claude, Codex) use the app as one of its users, who gives consent on the sign-in pages.
        builder.AddAuthorizationServerModule(server => server
            .UseSqlServerConnectionString(
                HostSettings.AuthorizationServerConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName)
            .AddPermissionGroup("read", PermissionEffect.Reads, CatalogPermissions.Read)
            .UseMcpClients(mcp =>
            {
                mcp.Policy = McpClientPolicy.VerifiedOnly;
                mcp.VerifiedClients = [KnownMcpClients.ClaudeCode, KnownMcpClients.Claude, KnownMcpClients.Codex];
            })
            .UseConsentMemory(ConsentMemory.AlwaysAsk)
            .UseNewConnectionNotice(NewConnectionNotice.None));
        builder.AddModeratoMcp();
        return builder;
    }
}
