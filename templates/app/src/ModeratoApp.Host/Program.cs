using ModeratoApp.Host;
using ModeratoApp.Host.Seeding;
#if (bff)
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Bff.SqlServer;
#endif
#if (authNone)
using Moderato.AspNetCore.Endpoints;
#endif
#if (authLocal)
using Moderato.Modules.Identity;
#endif
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.AddModeratoDefaults(HostSettings.Cultures);
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
builder.AddModeratoMultiTenancy();
#if (bff)
builder.AddModeratoBff();
// Server-side session (ADR-0047) in bff.Sessions (the Migrator creates it), in every environment: without it
// Development and Testing would use memory.
builder.AddModeratoBffSqlServerSessionStore(HostSettings.DefaultConnectionStringName);
#if (authWindows)
// Negotiate needs HTTP/1.1 on Kestrel (over TLS it prefers HTTP/2): Kestrel:EndpointDefaults:Protocols = Http1.
builder.AddModeratoBffWindowsSignIn();
#endif
#if (authLocal)
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString(
        HostSettings.IdentityConnectionStringName,
        fallbackName: HostSettings.DefaultConnectionStringName)
    .UseUsersPerTenant());
builder.AddModeratoBffLocalSignIn<IdentityModuleUser>();
#endif
#endif
#if (bearer)
builder.AddModeratoBearer();
#endif
#if (authNone)
// A scheme that never signs in: an endpoint requiring authorization answers 401 (ADR-0036).
builder.Services.AddModeratoNoSignIn();
#endif
builder.AddModeratoFrontend();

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
