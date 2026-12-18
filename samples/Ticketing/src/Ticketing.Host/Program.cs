using Ticketing.Host;
using Ticketing.Host.Seeding;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.MultiTenancy;
using Moderato.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

// Platform: telemetry, health, limits, container validation; context, tenants from configuration, auditing.
builder.AddModeratoServiceDefaults();
builder.Services.AddModeratoMultiTenancy(builder.Configuration);
builder.Services.AddModeratoAuditing();

// HTTP edge: problems, endpoints, ETags, idempotency, OpenAPI; user and tenant from the session cookie or the token.
builder.Services.AddModeratoProblemDetails();
builder.Services.AddModeratoEndpoints();
builder.Services.AddModeratoETags();
builder.Services.AddModeratoIdempotency();
// Catalog and Reservations each have a TicketType: Reservations' one gets its own schema name (ADR-0031).
builder.Services.AddOpenApi("v1"); // the native XML comment generator needs this call in the host project (descriptions, examples)
builder.Services.AddModeratoOpenApi(configure: options =>
{
    var defaultName = options.CreateSchemaReferenceId;
    options.CreateSchemaReferenceId = type =>
        type.Type == typeof(Reservations.Domain.Shared.Orders.TicketType) ? "ReservationsTicketType" : defaultName(type);
});
var isBff = HostSettings.IsBff(builder.Configuration);
if (isBff)
    builder.AddModeratoBff();   // Moderato:Bff: OIDC code flow + PKCE, session cookie for the API on this host
else
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();   // Authentication:Schemes:Bearer
builder.Services.AddAuthorization();
builder.Services.AddModeratoCurrentUser();
builder.Services.AddModeratoTenantResolution();

// The modules this host runs and their messaging and job adapters: AppModules.cs.
builder.AddAppModules();

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    await DemoData.SeedAsync(app.Services, CancellationToken.None);   // after the Migrator ran; demo data for a local run
    return;
}

app.UseModeratoServiceDefaults();
// Before the problem middleware: the culture is an AsyncLocal, so a problem written by an outer middleware (404, 401, 500)
// is only translated when the culture was set outside it.
app.UseRequestLocalization(localization => localization
    .SetDefaultCulture(HostSettings.Cultures[0])
    .AddSupportedCultures(HostSettings.Cultures)
    .AddSupportedUICultures(HostSettings.Cultures));
app.UseModeratoProblemDetails();
var frontend = FrontendHosting.Locate(app.Configuration, app.Environment);
if (frontend is not null) app.UseFrontend(frontend);   // the built web app; the API and the host's paths are untouched
app.UseAuthentication();
if (isBff) app.UseModeratoBff();   // requests with the session cookie need X-CSRF: 1 on the module endpoints
app.UseModeratoCurrentUser();
app.UseModeratoTenantResolution();
app.UseAuthorization();
app.UseModeratoIdempotency();

if (isBff) app.MapModeratoBff();   // /bff/login, /bff/logout, /bff/user
// Each module under its prefix: /api/<module>, framework modules /api/moderato/<module>; Moderato:Modules:<module>:RoutePrefix overrides.
IEndpointRouteBuilder modules = isBff ? app.MapGroup("").RequireBffCsrfHeader() : app;
modules.MapModules();
app.MapModeratoOpenApi();
app.MapModeratoHealthEndpoints();

await app.RunAsync();

/// <summary>The entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
