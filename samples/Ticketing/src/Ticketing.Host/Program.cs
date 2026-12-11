using Ticketing.Host;
using Ticketing.Host.Migrations;
using Ticketing.Host.Seeding;
using Catalog.Module;
using Reservations.Module;
using Payments.Module;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit;
using Moderato.MultiTenancy;
using Moderato.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

if (args is [DatabaseMigrations.Command, ..])
{
    await DatabaseMigrations.RunAsync(builder.Configuration, CancellationToken.None);
    return;
}

// Platform: telemetry, health, limits, container validation; context, tenants from configuration, auditing.
builder.AddModeratoServiceDefaults();
builder.Services.AddModeratoMultiTenancy(builder.Configuration);
builder.Services.AddModeratoAuditing();

// HTTP edge: problems, endpoints, ETags, idempotency, OpenAPI; user and tenant from the session cookie or the token.
builder.Services.AddModeratoProblemDetails();
builder.Services.AddModeratoEndpoints();
builder.Services.AddModeratoETags();
builder.Services.AddModeratoIdempotency();
builder.Services.AddModeratoOpenApi(configure: options => options.AddOperationTransformer((operation, context, _) =>
{
    // HEAD shares the operationId of its GET (MapGetAndHead); openapi-typescript refuses duplicates.
    if (HttpMethods.IsHead(context.Description.HttpMethod ?? string.Empty) && operation.OperationId is { } id)
        operation.OperationId = "Head" + id;
    return Task.CompletedTask;
}));
var isBff = HostSettings.IsBff(builder.Configuration);
if (isBff)
    builder.AddModeratoBff();   // Moderato:Bff: OIDC code flow + PKCE, session cookie for the API on this host
else
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();   // Authentication:Schemes:Bearer
builder.Services.AddAuthorization();
builder.Services.AddModeratoCurrentUser();
builder.Services.AddModeratoTenantResolution();

// Messaging and jobs: the adapter is a deployment choice.
builder.AddModeratoMessaging(messaging =>
{
    if (string.Equals(builder.Configuration[HostSettings.MessagingTransport], "AzureServiceBus", StringComparison.OrdinalIgnoreCase))
        messaging.UseAzureServiceBus();
    else
        messaging.UseInProcess();
});
builder.AddModeratoJobs(jobs =>
{
    if (string.Equals(builder.Configuration[HostSettings.JobsAdapter], "Hangfire", StringComparison.OrdinalIgnoreCase))
        jobs.UseHangfire(HostSettings.JobsConnectionStringName);
    else
        jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = builder.Configuration.GetValue(HostSettings.IsJobsWorkerEnabled, true));
});

// Modules: `dotnet new moderato-module` prints the lines to add here (plus `using Moderato.Modularity;` and the module namespace).
// The audit module needs at least one audited module, so it joins the host with the first module (HostSettings.AuditedModules).
builder.AddModule<CatalogModule>();
builder.AddModule<ReservationsModule>();
builder.AddModule<PaymentsModule>();
if (HostSettings.HasModules)
    builder.AddAuditModule(audit => audit
        .AuditedModules(HostSettings.AuditedModules)
        .UseSqlServerConnectionString(HostSettings.AuditConnectionStringName));

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    await DemoData.SeedAsync(app.Services, CancellationToken.None);   // after migrate; demo data for a local run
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
// MapModules refuses to run without modules.
IEndpointRouteBuilder modules = isBff ? app.MapGroup("").RequireBffCsrfHeader() : app;
if (HostSettings.HasModules) modules.MapModules();
app.MapModeratoOpenApi();
app.MapModeratoHealthEndpoints();

await app.RunAsync();

/// <summary>The entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
