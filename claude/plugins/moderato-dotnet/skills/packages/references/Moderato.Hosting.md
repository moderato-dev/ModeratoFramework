# Moderato.Hosting

The web host's `Program.cs` in one line per capability: `AddModeratoDefaults`, the capabilities, `UseModerato` builds the pipeline in its order for what was registered (ADR-0051).

## Install
1. `<PackageReference Include="Moderato.Hosting" />` in the web host (the app template has it); the sign-in package next to it: [Moderato.AspNetCore.Bff](Moderato.AspNetCore.Bff.md) for the cookie BFF.
2. `builder.AddModeratoDefaults(cultures)`, one line per capability, `app.UseModerato()`.

## Use
```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddModeratoDefaults(HostSettings.Cultures);   // languages.json: the first is the base language
builder.AddModeratoMultiTenancy();                     // tenants from Moderato:MultiTenancy:Tenants, tenant per request
builder.AddModeratoBff();                              // or builder.AddModeratoBearer(); without sign-in: builder.Services.AddModeratoNoSignIn()
builder.Services.AddOpenApi("v1");                     // in the host project: the XML comment generator intercepts this call
builder.AddAppModules();

var app = builder.Build();
var frontend = FrontendHosting.Locate(app.Configuration, app.Environment);   // the template's built web app
app.UseModerato(beforeAuthentication: frontend is null ? null : web => web.UseFrontend(frontend));
await app.RunAsync();
```
Switch BFF ↔ bearer: `AddModeratoBff()` ↔ `AddModeratoBearer()` (+ the `Moderato.AspNetCore.Bff` package; its session store line goes with it).

|Capability|Line|Package|
|-|-|-|
|Defaults|`builder.AddModeratoDefaults(cultures)`: service defaults, auditing, localization + request cultures, Problem Details, endpoints (incl. `AddAuthorization`), ETags, idempotency, OpenAPI conventions, current user|`Moderato.Hosting`|
|Multi-tenancy|`builder.AddModeratoMultiTenancy()`; own resolver: `builder.Services.AddModeratoTenantResolution<TResolver>()` after it|`Moderato.AspNetCore.MultiTenancy`|
|Cookie BFF|`builder.AddModeratoBff()` (+ `AddModeratoBffWindowsSignIn()`, `AddModeratoBffLocalSignIn<TUser>()`, a session store)|`Moderato.AspNetCore.Bff`|
|Bearer tokens|`builder.AddModeratoBearer()` (`Authentication:Schemes:Bearer`)|`Moderato.Hosting`|
|No sign-in|`builder.Services.AddModeratoNoSignIn()`|`Moderato.AspNetCore.Endpoints`|

## What UseModerato does
The eject: put these calls in place of the `UseModerato` line, in this order, and change what you need. A test keeps this list equal to the code.
1. `app.UseModeratoServiceDefaults()`
2. `app.UseRequestLocalization()`: the cultures of `AddModeratoDefaults`; before Problem Details, so outer 404/401/500 problems are translated
3. `app.UseModeratoProblemDetails()`
4. `beforeAuthentication(app)`, e.g. the built frontend
5. `app.UseAuthentication()`
6. With `AddModeratoBff()`: `app.UseRateLimiter()` (local sign-in only), `app.UseModeratoBff()`
7. `app.UseModeratoCurrentUser()`
8. With `AddModeratoMultiTenancy()`: `app.UseModeratoTenantResolution()`
9. `app.UseAuthorization()`
10. `app.UseModeratoIdempotency()`
11. With `AddModeratoBff()`: `app.MapModeratoBff()`, then the modules on `app.MapGroup("").RequireBffCsrfHeader()`
12. `.MapModules()` on the app, or on that group
13. `app.MapModeratoOpenApi()`
14. `app.MapModeratoHealthEndpoints()`

## Rules
- A sign-in package plugs into `UseModerato` through `ISignInPipeline` ([Moderato.AspNetCore.Endpoints](Moderato.AspNetCore.Endpoints.md)): middleware after authentication, its endpoints, the module group. One per host.
- Order and reasons: [api.md](../../dotnet-backend/references/api.md), Host pipeline.
