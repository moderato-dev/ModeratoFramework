using Banking.Domain.Shared;
using Banking.Host;
using Banking.Module;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.Hosting;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit;

var builder = WebApplication.CreateBuilder(args);

// <snippet:host-one-line-per-capability>
builder.AddModeratoDefaults(HostSettings.Cultures);   // platform, HTTP edge, current user (Moderato.Hosting)
builder.AddModeratoMultiTenancy();                     // tenants from configuration, tenant from the token
// Authentication:Schemes:Bearer; the cookie BFF: builder.AddModeratoBff()
builder.AddModeratoBearer();
// </snippet:host-one-line-per-capability>

// <snippet:adapters-chosen-in-code>
// The host's own settings: options with a Section constant, validated on start; read here, before the container exists.
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
var host = WebHostOptions.Read(builder.Configuration);

// Adapters are chosen in code: Development, Testing and the build-time OpenAPI run go without cloud services.
var isLocal = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment(
    "Testing") || BuildTimeDocument.IsGenerating;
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
        jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
    else
        jobs.UseHangfire(
            HostSettings.JobsConnectionStringName,
            fallbackName: BankingNames.DefaultConnectionStringName);
});
// </snippet:adapters-chosen-in-code>

// Modules.
builder.AddModule<BankingModule>();
builder.AddAuditModule(audit => audit
    .AuditedModules(BankingNames.Module)
    .UseSqlServerConnectionString(
        HostSettings.AuditConnectionStringName,
        fallbackName: BankingNames.DefaultConnectionStringName));

// <snippet:openapi-documents>
// One document per module and a combined one, after the last module. AddOpenApi is called here, in the host project:
// the native XML comment generator intercepts it.
builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));
// </snippet:openapi-documents>

var app = builder.Build();

app.UseModerato();   // the pipeline in its order; the eject: Moderato.Hosting.md, What UseModerato does

await app.RunAsync();

public partial class Program;
