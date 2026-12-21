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
using Microsoft.AspNetCore.Identity;
using Moderato.Modules.Identity;
#endif
using Moderato.AspNetCore.MultiTenancy;
using Microsoft.Extensions.Options;
using Moderato.Hosting;

var builder = WebApplication.CreateBuilder(args);

// One line per capability (Moderato.Hosting); UseModerato builds the pipeline for them.
// languages.json: telemetry, health, limits, problems, endpoints, ETags, idempotency, OpenAPI, current user
builder.AddModeratoDefaults(HostSettings.Cultures);
// this host's own settings (Host)
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
// tenants from Moderato:MultiTenancy:Tenants; the tenant from the session cookie or the token
builder.AddModeratoMultiTenancy();
#if (bff)
// Moderato:Bff: OIDC code flow + PKCE, session cookie for the API on this host; bearer tokens instead:
// builder.AddModeratoBearer()
builder.AddModeratoBff();
// The session lives server side (ADR-0047): the cookie holds a key, the encrypted ticket sits in SQL Server
// (bff.Sessions, connection string Default; the Migrator creates the table). Registered in every environment; without
// it Development and Testing would use memory.
builder.AddModeratoBffSqlServerSessionStore(HostSettings.DefaultConnectionStringName);
#if (authWindows)
// windows: Negotiate (Kerberos/NTLM) once at /bff/login?scheme=windows, then the same session cookie. Without
// Moderato:Bff:Authority (production) it is the only sign-in; Development and Testing also sign in through the fake
// provider. On Kestrel Negotiate needs HTTP/1.1 (over TLS Kestrel prefers HTTP/2): Kestrel:EndpointDefaults:Protocols =
// Http1.
builder.AddModeratoBffWindowsSignIn();
#endif
#if (authLocal)
// local: ASP.NET Core Identity accounts (identity module, schema identity; connection string Identity, else Default).
// /bff/login?scheme=local serves the BFF's sign-in form, then the same session cookie. Without Moderato:Bff:Authority
// (production) it is the only sign-in; Development and Testing also sign in through the fake provider. Identity's
// options: services.Configure<IdentityOptions>.
builder.AddIdentityModule(identity => identity.UseSqlServerConnectionString(
    HostSettings.IdentityConnectionStringName,
    fallbackName: HostSettings.DefaultConnectionStringName));
builder.AddModeratoBffLocalSignIn<IdentityUser>();
#endif
#endif
#if (bearer)
// Authentication:Schemes:Bearer; the cookie BFF instead: builder.AddModeratoBff() (+ Moderato.AspNetCore.Bff)
builder.AddModeratoBearer();
#endif
#if (authNone)
// No user sign-in (--auth none): a scheme that never signs in, so an endpoint requiring authorization answers 401
// (ADR-0036).
builder.Services.AddModeratoNoSignIn();
#endif
// the native XML comment generator needs this call in the host project (descriptions, examples)
builder.Services.AddOpenApi("v1");

// The modules this host runs and their messaging and job adapters: AppModules.cs.
builder.AddAppModules();

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    // after the Migrator ran; demo data for a local run
    await DemoData.SeedAsync(app.Services, CancellationToken.None);
    return;
}

// The pipeline in its order; to change it, eject: Moderato.Hosting's package page, What UseModerato does.
var frontend = FrontendHosting.Locate(
    app.Services.GetRequiredService<IOptions<WebHostOptions>>().Value,
    app.Environment);
// the built web app; the API and the host's paths are untouched
app.UseModerato(beforeAuthentication: frontend is null ? null : web => web.UseFrontend(frontend));

await app.RunAsync();

/// <summary>The entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
