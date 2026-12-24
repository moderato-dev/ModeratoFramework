using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.Hosting;
using Moderato.Modules.Identity;
using Moderato.ServiceDefaults;
using Ticketing.Host;
using Ticketing.Host.Seeding;

var builder = WebApplication.CreateBuilder(args);

builder.AddModeratoDefaults(HostSettings.Cultures);
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
builder.AddModeratoMultiTenancy();
builder.AddModeratoBff();
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString(
        HostSettings.IdentityConnectionStringName,
        fallbackName: HostSettings.DefaultConnectionStringName)
    .UseUsersPerTenant());
builder.AddModeratoIdentity(identity => identity.UseProviderManagedUsers(HostSettings.RoleMap));
builder.AddModeratoFrontend();
// Shared with tools/FakePsp, which signs the webhooks with it: generated in Development (user secrets).
builder.AddModeratoSharedSecret(HostSettings.FakePspWebhookSecretKey);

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

await app.RunAsync();

public partial class Program;
