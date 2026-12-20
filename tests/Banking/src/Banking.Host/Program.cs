using Banking.Domain.Shared;
using Banking.Host;
using Banking.Module;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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

// Platform: telemetry, health, limits, container validation; context, tenants from configuration, auditing.
builder.AddModeratoServiceDefaults();
builder.Services.AddModeratoMultiTenancy(builder.Configuration);
builder.Services.AddModeratoAuditing();

// HTTP edge: problems, endpoints (incl. AddAuthorization), ETags, idempotency, OpenAPI; user and tenant from the token.
builder.Services.AddModeratoProblemDetails();
builder.Services.AddModeratoEndpoints();
builder.Services.AddModeratoETags();
builder.Services.AddModeratoIdempotency();
builder.Services.AddOpenApi("v1"); // the native XML comment generator needs this call in the host project (descriptions, examples)
builder.Services.AddModeratoOpenApi();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();   // Authentication:Schemes:Bearer
builder.Services.AddModeratoCurrentUser();
builder.Services.AddModeratoTenantResolution();

// <snippet:adapters-chosen-in-code>
// Adapters are chosen in code: Development, Testing and the build-time OpenAPI run go without cloud services.
var isLocal = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing") || BuildTimeDocument.IsGenerating;
builder.AddModeratoMessaging(messaging =>
{
    if (isLocal)
        messaging.UseInProcess();
    else
        messaging.UseAzureServiceBus();
});
builder.AddModeratoJobs(jobs =>
{
    if (isLocal)
        jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = builder.Configuration.GetValue(HostSettings.IsJobsWorkerEnabled, true));
    else
        jobs.UseHangfire(HostSettings.JobsConnectionStringName);
});
// </snippet:adapters-chosen-in-code>

// Modules.
builder.AddModule<BankingModule>();
builder.AddAuditModule(audit => audit
    .AuditedModules(BankingNames.Module)
    .UseSqlServerConnectionString(HostSettings.AuditConnectionStringName));

var app = builder.Build();

app.UseModeratoServiceDefaults();
// Before the problem middleware: the culture is an AsyncLocal, so a problem written by an outer middleware (404, 401, 500)
// is only translated when the culture was set outside it.
app.UseRequestLocalization(localization => localization
    .SetDefaultCulture(HostSettings.Cultures[0])
    .AddSupportedCultures(HostSettings.Cultures)
    .AddSupportedUICultures(HostSettings.Cultures));
app.UseModeratoProblemDetails();
app.UseAuthentication();
app.UseModeratoCurrentUser();
app.UseModeratoTenantResolution();
app.UseAuthorization();
app.UseModeratoIdempotency();

app.MapModules();
app.MapModeratoOpenApi();
app.MapModeratoHealthEndpoints();

await app.RunAsync();

/// <summary>The entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
