# Moderato.Hosting

The web host's `Program.cs` in one line per capability: `AddModeratoDefaults`, the capabilities, `UseModerato` builds the pipeline in its order for what was registered (ADR-0051).

## Install
1. `<PackageReference Include="Moderato.Hosting" />` in the web host (the app template has it); the sign-in package next to it: [Moderato.AspNetCore.Bff](Moderato.AspNetCore.Bff.md) for the cookie BFF.
2. `builder.AddModeratoDefaults(cultures)`, one line per capability, `app.UseModerato()`.

## Use
```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddModeratoDefaults(HostSettings.Cultures);   // languages.json: the first is the base language
builder.AddModeratoMultiTenancy(tenants => tenants.UsePath("/t/{tenant}"));   // tenants from Moderato:MultiTenancy:Tenants; how a request names its tenant: no default
builder.AddModeratoBff();                              // or builder.AddModeratoBearer(); without sign-in: builder.Services.AddModeratoNoSignIn()
builder.AddModeratoFrontend();                         // the built web app, its /config.json and the environment (Moderato:Frontend)
builder.Services.AddOpenApi("v1");                     // in the host project: the XML comment generator intercepts this call
builder.AddAppModules();

var app = builder.Build();
app.UseModerato();
await app.RunAsync();
```
Switch BFF ↔ bearer: `AddModeratoBff()` ↔ `AddModeratoBearer()` (+ the `Moderato.AspNetCore.Bff` package; its session store line goes with it).

|Capability|Line|Package|
|-|-|-|
|Defaults|`builder.AddModeratoDefaults(cultures)`: service defaults, auditing, localization + request cultures, Problem Details, endpoints (incl. `AddAuthorization`), ETags, idempotency, OpenAPI conventions, current user|`Moderato.Hosting`|
|Multi-tenancy|`builder.AddModeratoMultiTenancy(tenants => ...)` with one or more [tenant resolvers](Moderato.AspNetCore.MultiTenancy.md#choose-the-resolvers)|`Moderato.AspNetCore.MultiTenancy`|
|Units|`builder.AddModeratoUnits(units => ...)`: how a request names its unit|[`Moderato.AspNetCore.Units`](Moderato.AspNetCore.Units.md)|
|Cookie BFF|`builder.AddModeratoBff()` (+ `AddModeratoBffWindowsSignIn()`, `AddModeratoBffLocalSignIn<TUser>()`, a session store)|`Moderato.AspNetCore.Bff`|
|Bearer tokens|`builder.AddModeratoBearer()` (`Authentication:Schemes:Bearer`)|`Moderato.Hosting`|
|No sign-in|`builder.Services.AddModeratoNoSignIn()`|`Moderato.AspNetCore.Endpoints`|
|Web app|`builder.AddModeratoFrontend()`: the build, `/config.json`, `Moderato-Environment` header (below)|`Moderato.Hosting`|

## Frontend (ADR-0028, ADR-0054)
`AddModeratoFrontend()` binds `ModeratoFrontendOptions` (`Moderato:Frontend`, validated on start); `UseModerato` then calls `UseModeratoFrontend()`:
- Every response: header `Moderato-Environment: <Environment>` (CORS exposes it), for a web app hosted apart.
- Build found (`Path`, else `wwwroot`, else `../web/dist`): its files (`/assets` cached for good); `index.html` for every GET/HEAD that matched no endpoint, outside `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar`, `/.well-known`, `/account`; `GET /config.json` = the built `config.json` + `environment` and, with `UsePath`, `tenantPath` and `unitPaths` (no-cache; also for a signed-in user without a tenant). No build: API only.
- Sign-in pages in the build (`account/`, [sign-in-pages.md](../../../../moderato-react/skills/react-frontend/references/sign-in-pages.md)): `GET /account` and `/sign-in-refused`, never cached or framed, with a content security policy that runs only the scripts of the build (`account/script-hashes.json`). `/account…` is no route of the app.

|Key|Default|In `config.json` `environment`|
|-|-|-|
|`Path`|`wwwroot`, else `../web/dist`|-|
|`Environment`|`IHostEnvironment.EnvironmentName`|`name`|
|`EnvironmentLabel`|shell's label for the name (`ACC`)|`label`|
|`EnvironmentTone`|shell's tone (`Info`/`Success`/`Warning`/`Danger`)|`tone`|
|`IsEnvironmentBannerShown`|shell's rule: all but `Production`|`isBannerShown`|

## What UseModerato does
The eject: put these calls in place of the `UseModerato` line, in this order, and change what you need. A test keeps this list equal to the code.
1. `app.UseModeratoServiceDefaults()`
2. `app.UseRequestLocalization()`: the cultures of `AddModeratoDefaults`; before Problem Details, so outer 404/401/500 problems are translated
3. `app.UseModeratoProblemDetails()`
4. With `AddModeratoMultiTenancy()`: `app.UseModeratoTenantAddress()`: before static files, so a tenant path or subdomain also serves the web app
5. With `AddModeratoUnits()`: `app.UseModeratoUnitAddress()`
6. With `AddModeratoFrontend()`: `app.UseModeratoFrontend()`
7. `beforeAuthentication(app)`
8. `app.UseAuthentication()`
9. With `AddModeratoBff()`: `app.UseModeratoBff()`
10. `app.UseModeratoCurrentUser()`
11. With `AddModeratoMultiTenancy()`: `app.UseModeratoTenantResolution()`
12. With `AddModeratoUnits()`: `app.UseModeratoUnitResolution()`: before authorization, so a permission is asked on the unit
13. `app.UseAuthorization()`
14. `app.UseModeratoIdempotency()`
15. With `AddModeratoBff()`: `app.MapModeratoBff()`, then the modules on `app.MapGroup("").RequireBffCsrfHeader()`
16. `.MapModules()` on the app, or on that group
17. With `AddModeratoUnits()`: `app.MapModeratoUnitBreadcrumb()`
18. `app.MapModeratoOpenApi()`
19. `app.MapModeratoHealthEndpoints()`

## Rules
- A sign-in package plugs into `UseModerato` through `ISignInPipeline` ([Moderato.AspNetCore.Endpoints](Moderato.AspNetCore.Endpoints.md)): middleware after authentication, its endpoints, the module group. One per host.
- Order and reasons: [api.md](../../dotnet-backend/references/api.md), Host pipeline.
