using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Hosting;
using Ticketing.Host;
using Ticketing.Host.Seeding;

var builder = WebApplication.CreateBuilder(args);

// One line per capability (Moderato.Hosting); UseModerato builds the pipeline for them.
builder.AddModeratoDefaults(HostSettings.Cultures);
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
builder.AddModeratoMultiTenancy();
builder.AddModeratoBff();   // Moderato:Bff: OIDC code flow + PKCE, session cookie for the API on this host
// the native XML comment generator needs this call in the host project (descriptions, examples)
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

// The modules this host runs and their messaging and job adapters: AppModules.cs.
builder.AddAppModules();

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    // after the Migrator ran; demo data for a local run
    await DemoData.SeedAsync(app.Services, CancellationToken.None);
    return;
}

var frontend = FrontendHosting.Locate(
    app.Services.GetRequiredService<IOptions<WebHostOptions>>().Value,
    app.Environment);
// the built web app; the API and the host's paths are untouched
app.UseModerato(beforeAuthentication: frontend is null ? null : web => web.UseFrontend(frontend));

await app.RunAsync();

/// <summary>The entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
