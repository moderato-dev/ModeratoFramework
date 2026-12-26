#if (authLocal)
using Azure.Identity;
#endif
using ModeratoApp.Host;
using ModeratoApp.Host.Seeding;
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
#if (!singleTenant)
using Moderato.AspNetCore.MultiTenancy;
#endif
using Moderato.AspNetCore.OpenApi;
using Moderato.Hosting;
#if (authLocal)
using Moderato.ServiceDefaults;
#endif

var builder = WebApplication.CreateBuilder(args);
#if (authLocal)

// In Azure the secrets come from Key Vault: secret A--B is the setting A:B.
if (builder.Configuration[HostSettings.KeyVaultUriKey] is { Length: > 0 } vault)
    builder.Configuration.AddAzureKeyVault(
        new Uri(vault),
        new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
#endif

builder.AddModeratoDefaults(HostSettings.Cultures);
// Each server counts the calls for itself. One count over all servers: limits.CountWith(...) with your own counter.
builder.AddModeratoRateLimits(limits => limits.CountPerServer());
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
#if (!singleTenant)
// How a request names its tenant (ADR-0064): one or more. Two that disagree are refused.
builder.AddModeratoMultiTenancy(tenants =>
{
#if (byPath)
    tenants.UsePath("/t/{tenant}");
#endif
#if (bySubdomain)
    tenants.UseSubdomain("localhost", "example.com");   // your domain instead of example.com
#endif
#if (byHeader)
    tenants.UseHeader();
#endif
#if (bySession && bff)
    tenants.UseSessionChoice();
#endif
#if (byClaim)
    tenants.UseClaim();
#endif
});
#if (tenantDb)
builder.AddTenantsModule(tenants => tenants
    .UseSqlServerConnectionString(
        HostSettings.TenantsConnectionStringName,
        fallbackName: HostSettings.DefaultConnectionStringName)
    .CreatedByPlatformAdmins()
    .ReserveOldSlugs());
#endif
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
    .ManageRoles(roles => roles.UseTenantAdminRole(AppRoles.Admin)));
builder.AddModeratoIdentity(identity => identity
    .AddAppRoles()
    // Refuse: tell the person to sign in the way they did before. CodeByMail or OldSignIn links the new login after
    // proof; those need AddLoginLinks() (package Moderato.Modules.Identity.AccountMail) and mail.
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
builder.AddModeratoFrontend();

builder.AddAppModules();
// One OpenAPI document per module and a combined one (ADR-0031). AddOpenApi is called here, in the host project: the
// native XML comment generator intercepts it.
builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    await DemoData.SeedAsync(app.Services, CancellationToken.None);
    return;
}

app.UseModerato();
#if (aiClients)
app.MapModeratoMcp(HostSettings.McpEndpoint, mcp => mcp.AddModules());
#endif

await app.RunAsync();

public partial class Program;
