using Banking.Application.Contracts;
using Banking.Application.Contracts.Branches;
using Banking.Domain.Shared;
using Banking.Host;
using Banking.Module;
using Moderato.AspNetCore.Mcp;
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
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Settings.AzureKeyVault;
using Moderato.Units.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// <snippet:host-one-line-per-capability>
builder.AddModeratoDefaults(HostSettings.Cultures);   // platform, HTTP edge, current user (Moderato.Hosting)
builder.AddModeratoRateLimits(limits => limits.CountPerServer());   // or .CountWith(...): one count over all servers
builder.AddModeratoMultiTenancy(tenants => tenants    // tenants from configuration
    .UseClaim()                                        // the tenant of the token
    .UsePath("/t/{tenant}"));                          // or of the URL: /t/acme/accounts
// Authentication:Schemes:Bearer; the cookie BFF: builder.AddModeratoBff()
builder.AddModeratoBearer();
// </snippet:host-one-line-per-capability>
// <snippet:host-units>
builder.AddModeratoUnits(units => units
    .UsePath<Branch>("/r/{region}/b/{branch}")               // behind the tenant path: /t/acme/r/flanders/b/ghent
    .ListWith<Region>(BankingPermissions.BoxesRead)           // the lists of the breadcrumb: who sees which units
    .ListWith<Branch>(BankingPermissions.BoxesRead));
// </snippet:host-units>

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
            fallbackName: HostSettings.DefaultConnectionStringName);
});
// </snippet:adapters-chosen-in-code>

// <snippet:secret-store-chosen-in-code>
// The values of secret settings. The vault is first called for a key an admin set: one in user secrets needs none.
builder.Services.AddAzureKeyVaultSecretStore();
// </snippet:secret-store-chosen-in-code>

// Modules.
builder.AddModule<BankingModule>();
builder.AddAuditModule(audit => audit
    .AuditedModules(BankingNames.Module)
    .UseSqlServerConnectionString(
        HostSettings.AuditConnectionStringName,
        fallbackName: HostSettings.DefaultConnectionStringName));

// <snippet:openapi-documents>
// One document per module and a combined one, after the last module. AddOpenApi is called here, in the host project:
// the native XML comment generator intercepts it.
builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));
// </snippet:openapi-documents>

// <snippet:host-mcp>
// AI clients (Claude, Codex) call the tools of the modules as a user of the app; no line, no way in (ADR-0063).
builder.AddModeratoMcp();
// <snippet-hide>

var app = builder.Build();

app.UseModerato();   // the pipeline in its order; the eject: Moderato.Hosting.md, What UseModerato does
// </snippet-hide>
app.MapModeratoMcp(HostSettings.McpEndpoint, mcp => mcp.AddModules());   // after app.UseModerato()
// </snippet:host-mcp>

await app.RunAsync();

public partial class Program;
