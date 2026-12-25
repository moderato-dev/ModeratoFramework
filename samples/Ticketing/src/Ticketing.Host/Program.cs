using Catalog.Application.Contracts;
using Microsoft.AspNetCore.OpenApi;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Mcp;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Hosting;
using Moderato.Modules.AuthorizationServer;
using Moderato.Modules.Identity;
using Moderato.Modules.Tenants;
using Moderato.ServiceDefaults;
using Ticketing.Host;
using Ticketing.Host.Seeding;
using Ticketing.Host.SigningUp;

var builder = WebApplication.CreateBuilder(args);

builder.AddModeratoDefaults(HostSettings.Cultures);
builder.AddModeratoRateLimits(limits => limits.CountPerServer());
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
builder.AddModeratoBff();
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
    .ManageRoles(roles => roles.UseTenantAdminRole(AppRoles.Admin)));
builder.AddModeratoIdentity(identity => identity.AddAppRoles());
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
    .UseConsentMemory(ConsentMemory.AlwaysAsk));
builder.AddModeratoMcp();
builder.AddModeratoFrontend();
// Shared with tools/FakePsp, which signs the webhooks with it: generated in Development (user secrets).
builder.AddModeratoSharedSecret(HostSettings.FakePspWebhookSecretKey);
// In the host project: the native XML comment generator intercepts this call.
builder.Services.AddOpenApi("v1");
// Catalog and Reservations each have a TicketType: Reservations' one gets its own schema name (ADR-0031).
builder.Services.Configure<OpenApiOptions>("v1", options =>
{
    var defaultName = options.CreateSchemaReferenceId;
    options.CreateSchemaReferenceId = type =>
        type.Type == typeof(Reservations.Domain.Shared.Orders.TicketType)
            ? "ReservationsTicketType"
            : defaultName(type);
});

builder.Services.AddScoped<SignUpHandler>();
builder.AddAppModules();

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
