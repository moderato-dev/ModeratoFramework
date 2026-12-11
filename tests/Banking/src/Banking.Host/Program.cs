using Banking.Domain.Shared;
using Banking.Host;
using Banking.Host.Migrations;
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

if (args is [DatabaseMigrations.Command, ..])
{
    await DatabaseMigrations.RunAsync(builder.Configuration, CancellationToken.None);
    return;
}

// Platform: telemetry, health, limits, container validation; context, tenants from configuration, auditing.
builder.AddModeratoServiceDefaults();
builder.Services.AddModeratoMultiTenancy(builder.Configuration);
builder.Services.AddModeratoAuditing();

// HTTP edge: problems, endpoints, ETags, idempotency, OpenAPI; user and tenant from the token.
builder.Services.AddModeratoProblemDetails();
builder.Services.AddModeratoEndpoints();
builder.Services.AddModeratoETags();
builder.Services.AddModeratoIdempotency();
builder.Services.AddModeratoOpenApi();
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
