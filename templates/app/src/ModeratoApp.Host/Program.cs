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
using Moderato.Modules.Identity.Infrastructure;
#endif
#if (!singleTenant)
using Moderato.AspNetCore.MultiTenancy;
#endif
using Moderato.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.AddModeratoDefaults(HostSettings.Cultures);
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
#if (!singleTenant)
// How a request names its tenant (ADR-0064): one or more. Two that disagree are refused.
builder.AddModeratoMultiTenancy(tenants =>
{
#if (byPath)
    tenants.UsePath("/t/{tenant}");
#endif
#if (bySubdomain)
    tenants.UseSubdomain("localhost", "example.com");   // your domain instead of example.com
#endif
#if (byHeader)
    tenants.UseHeader();
#endif
#if (bySession && bff)
    tenants.UseSessionChoice();
#endif
#if (byClaim)
    tenants.UseClaim();
#endif
});
#endif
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
#if (singleTenant)
        fallbackName: HostSettings.DefaultConnectionStringName));
#else
        fallbackName: HostSettings.DefaultConnectionStringName)
    .UseUsersPerTenant());
#endif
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
// In the host project: the native XML comment generator intercepts this call.
builder.Services.AddOpenApi("v1");

builder.AddAppModules();

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    await DemoData.SeedAsync(app.Services, CancellationToken.None);
    return;
}

app.UseModerato();

await app.RunAsync();

public partial class Program;
