using ModeratoApp.Host;
using ModeratoApp.Host.Seeding;
#if (signIn)
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Bff.SqlServer;
#endif
#if (authLocal)
using Microsoft.AspNetCore.Identity;
using Moderato.Modules.Identity;
#endif
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing;
using Moderato.Localization;
using Moderato.MultiTenancy;
using Moderato.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

// Platform: telemetry, health, limits, container validation; context, tenants from configuration, auditing.
builder.AddModeratoServiceDefaults();
builder.Services.AddModeratoMultiTenancy(builder.Configuration);
builder.Services.AddModeratoAuditing();
builder.Services.AddModeratoLocalization(localization => localization.BaseLanguage = HostSettings.Cultures[0]);   // languages.json

// The modules this host runs and their messaging and job adapters: AppModules.cs.
builder.AddAppModules();

// HTTP edge: problems, endpoints (incl. AddAuthorization), ETags, idempotency, OpenAPI; user and tenant from the session cookie or the token.
builder.Services.AddModeratoProblemDetails();
builder.Services.AddModeratoEndpoints();
builder.Services.AddModeratoETags();
builder.Services.AddModeratoIdempotency();
builder.Services.AddOpenApi("v1"); // the native XML comment generator needs this call in the host project (descriptions, examples)
builder.Services.AddModeratoOpenApi();
#if (signIn)
var isBff = HostSettings.IsBff(builder.Configuration);
if (isBff)
{
    builder.AddModeratoBff();   // Moderato:Bff: OIDC code flow + PKCE, session cookie for the API on this host
    // The session lives server side (ADR-0047): the cookie holds a key, the encrypted ticket sits in SQL Server (bff.Sessions, connection
    // string Default; the Migrator creates the table). Registered in every environment; without it Development and Testing would use memory.
    builder.AddModeratoBffSqlServerSessionStore(HostSettings.DefaultConnectionStringName);
#if (authWindows)
    // windows: Negotiate (Kerberos/NTLM) once at /bff/login?scheme=windows, then the same session cookie. Without
    // Moderato:Bff:Authority (production) it is the only sign-in; Development and Testing also sign in through the fake provider.
    // On Kestrel Negotiate needs HTTP/1.1 (over TLS Kestrel prefers HTTP/2): Kestrel:EndpointDefaults:Protocols = Http1.
    builder.AddModeratoBffWindowsSignIn();
#endif
#if (authLocal)
    // local: ASP.NET Core Identity accounts (identity module, schema identity; connection string Identity, else Default). /bff/login?scheme=local
    // serves the BFF's sign-in form, then the same session cookie. Without Moderato:Bff:Authority (production) it is the only
    // sign-in; Development and Testing also sign in through the fake provider. Identity's options: services.Configure<IdentityOptions>.
    builder.AddIdentityModule(identity => identity.UseSqlServerConnectionString(HostSettings.IdentityConnectionStringName, fallbackName: HostSettings.DefaultConnectionStringName));
    builder.AddModeratoBffLocalSignIn<IdentityUser>();
#endif
}
else
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();   // Authentication:Schemes:Bearer
#else
// No user sign-in (--auth none): a scheme that never signs in, so an endpoint requiring authorization answers 401 (ADR-0036).
builder.Services.AddModeratoNoSignIn();
#endif
builder.Services.AddModeratoCurrentUser();
builder.Services.AddModeratoTenantResolution();

var app = builder.Build();

if (args is [DemoData.Command, ..])
{
    await DemoData.SeedAsync(app.Services, CancellationToken.None);   // after the Migrator ran; demo data for a local run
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
#if (signIn)
app.UseAuthentication();
#if (authLocal)
if (isBff) app.UseRateLimiter();   // the sign-in post: 10 per minute per IP (BffDefaults.LocalSignInRateLimiterPolicy)
#endif
if (isBff) app.UseModeratoBff();   // requests with the session cookie need X-CSRF: 1 on the module endpoints
#endif
app.UseModeratoCurrentUser();
app.UseModeratoTenantResolution();
app.UseAuthorization();
app.UseModeratoIdempotency();

#if (signIn)
if (isBff) app.MapModeratoBff();   // /bff/login, /bff/logout, /bff/user, /bff/schemes
// Each module under its prefix: /api/<module>, framework modules /api/moderato/<module>; Moderato:Modules:<module>:RoutePrefix overrides.
IEndpointRouteBuilder modules = isBff ? app.MapGroup("").RequireBffCsrfHeader() : app;
modules.MapModules();
#else
// Each module under its prefix: /api/<module>, framework modules /api/moderato/<module>; Moderato:Modules:<module>:RoutePrefix overrides.
app.MapModules();
#endif
app.MapModeratoOpenApi();
app.MapModeratoHealthEndpoints();

await app.RunAsync();

/// <summary>The entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
