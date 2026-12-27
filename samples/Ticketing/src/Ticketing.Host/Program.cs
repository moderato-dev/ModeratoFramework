using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Venues;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Mcp;
using Moderato.AspNetCore.OpenApi;
using Moderato.Hosting;
using Moderato.Modules.AuthorizationServer;
using Moderato.Modules.Identity;
using Moderato.Modules.Identity.AccountMail;
using Moderato.Modules.Tenants;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.ServiceDefaults;
using Moderato.Units.AspNetCore;
using Ticketing.Host;
using Ticketing.Host.Seeding;
using Ticketing.Host.SigningUp;

var builder = WebApplication.CreateBuilder(args);

builder.AddModeratoDefaults(HostSettings.Cultures);
builder.AddModeratoRateLimits(limits => limits.CountPerServer());
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
builder.AddModeratoBff();
// The app itself asks nothing extra; an organisation may ask a second step of its roles.
builder.AddModeratoSignInRequirements(requirements => requirements.LetTenantsRequireMore());
// A venue is the one unit type: /v/city-theatre/...; the breadcrumb lists the venues a user may read.
builder.AddModeratoUnits(units => units
    .UsePath<Venue>("/v/{venue}")
    .ListWith<Venue>(CatalogPermissions.Read));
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
    .ManageRoles(roles => roles.UseTenantAdminRole(AppRoles.Admin))
    .AddInvitations(InvitationAcceptance.OnlyInvitedAddress)
    .AddLoginLinks());
builder.AddModeratoIdentity(identity => identity
    .AddAppRoles()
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
builder.AddModeratoFrontend();
// Shared with tools/FakePsp, which signs the webhooks with it: generated in Development (user secrets).
builder.AddModeratoSharedSecret(HostSettings.FakePspWebhookSecretKey);

builder.Services.AddScoped<SignUpOrganisationHandler>();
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
app.MapModeratoMcp(HostSettings.McpEndpoint, mcp => mcp.AddModules());
SignUpEndpoint.Map(app.MapGroup("/api").RequireBffCsrfHeader());

await app.RunAsync();

public partial class Program;
