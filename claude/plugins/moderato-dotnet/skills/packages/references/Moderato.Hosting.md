# Moderato.Hosting

The web host in one line per capability: `AddModeratoDefaults`, the capabilities, `UseModerato` builds the pipeline in its order for what was registered (ADR-0051).

## Install
1. `<PackageReference Include="Moderato.Hosting" />` in the web host (the app template has it); the sign-in package next to it: [Moderato.AspNetCore.Bff](Moderato.AspNetCore.Bff.md) for the cookie BFF.
2. `builder.AddModeratoDefaults(cultures)`, one line per capability, `app.UseModerato()`. An app has the lines per part in `Setup/` ([api.md](../../dotnet-backend/references/api.md#host-pipeline)); in one file they are:

## Use
```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddModeratoDefaults(HostSettings.Cultures);   // languages.json: the first is the base language
builder.AddModeratoRateLimits(limits => limits.CountPerServer());   // how calls are counted: no default
builder.AddModeratoMultiTenancy(tenants => tenants.UsePath("/t/{tenant}"));   // tenants from Moderato:MultiTenancy:Tenants; how a request names its tenant: no default
builder.AddModeratoBff();                              // or builder.AddModeratoBearer(); without sign-in: builder.Services.AddModeratoNoSignIn()
builder.AddModeratoFrontend();                         // the built web app, its /config.json and the environment (Moderato:Frontend)
builder.AddReferencedModules();
// after the modules: an OpenAPI document per module and a combined one; the XML comment generator intercepts AddOpenApi here
builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));

var app = builder.Build();
app.UseModerato();
await app.RunAsync();
```
Switch BFF ↔ bearer: `AddModeratoBff()` ↔ `AddModeratoBearer()` (+ the `Moderato.AspNetCore.Bff` package; its session store line goes with it).

|Capability|Line|Package|
|-|-|-|
|Defaults|`builder.AddModeratoDefaults(cultures)`: service defaults, auditing, localization + request cultures, Problem Details, endpoints (incl. `AddAuthorization`), ETags, idempotency, OpenAPI conventions, current user|`Moderato.Hosting`|
|Rate limits|`builder.AddModeratoRateLimits(limits => ...)` (below); required|`Moderato.Hosting`|
|Multi-tenancy|`builder.AddModeratoMultiTenancy(tenants => ...)` with one or more [tenant resolvers](Moderato.MultiTenancy.AspNetCore.md#choose-the-resolvers)|`Moderato.MultiTenancy.AspNetCore`|
|Units|`builder.AddModeratoUnits(units => ...)`: how a request names its unit|[`Moderato.Units.AspNetCore`](Moderato.Units.AspNetCore.md)|
|Cookie BFF|`builder.AddModeratoBff()` (+ `AddModeratoBffWindowsSignIn()`, `AddModeratoBffLocalSignIn<TUser>()`, a session store)|`Moderato.AspNetCore.Bff`|
|Bearer tokens|`builder.AddModeratoBearer()` (`Authentication:Schemes:Bearer`)|`Moderato.Hosting`|
|No sign-in|`builder.Services.AddModeratoNoSignIn()`|`Moderato.AspNetCore.Endpoints`|
|Web app|`builder.AddModeratoFrontend()`: the build, `/config.json`, `Moderato-Environment` header (below)|`Moderato.Hosting`|

## Frontend (ADR-0028, ADR-0054)
`AddModeratoFrontend()` binds `ModeratoFrontendOptions` (`Moderato:Frontend`, validated on start); `UseModerato` then calls `UseModeratoFrontend()`:
- Every response: header `Moderato-Environment: <Environment>` (CORS exposes it), for a web app hosted apart.
- Build found (`Path`, else `wwwroot`, else `../web/app/dist`): its files (`/assets` cached for good); `index.html` for every GET/HEAD that matched no endpoint, outside `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar`, `/.well-known`, `/account`; `GET /config.json` (also without a build, for the Vite dev server) = the built `config.json` if any + `environment` and, with `UsePath`, `tenantPath` and `unitPaths` (no-cache; also for a signed-in user without a tenant). No build: API only.
- Sign-in pages in the build (`account/`, [sign-in-pages.md](../../../../moderato-react/skills/react-frontend/references/sign-in-pages.md)): `GET /account`, `/account/connect-refused`, `/account/forgot-password`, `/account/reset-password`, `/account/confirm-email`, `/account/accept-invitation` and `/sign-in-refused`, never cached or framed, with a content security policy that runs only the scripts of the build (`account/script-hashes.json`). `/account…` is no route of the app.

|Key|Default|In `config.json` `environment`|
|-|-|-|
|`Path`|`wwwroot`, else `../web/app/dist`|-|
|`Environment`|`IHostEnvironment.EnvironmentName`|`name`|
|`EnvironmentLabel`|shell's label for the name (`ACC`)|`label`|
|`EnvironmentTone`|shell's tone (`Info`/`Success`/`Warning`/`Danger`)|`tone`|
|`IsEnvironmentBannerShown`|shell's rule: all but `Production`|`isBannerShown`|

## Rate limits
Over a limit: 429 with `Retry-After`. The host chooses how calls are counted, else it does not start:
|Choice|Meaning|
|-|-|
|`limits.CountPerServer()`|Each server counts for itself: three servers allow up to three times the limit|
|`limits.CountWith((services, count) => …)`|Your own native `RateLimiter` per `RateLimitCount` (`Key`, `PermitLimit`, `Window`), e.g. one count for all servers. Its lease gives `MetadataName.RetryAfter`|
|`limits.LeaveToGateway()`|No limits here, also not the strict ones: a gateway limits already|

|Setting (`Moderato:RateLimits`)|Default|Counts|
|-|-|-|
|`RequestsPerUser`|300|One user in one tenant, apart for the browser session and each application; without sign-in one IP address (IPv6: one /64 network)|
|`RequestsPerApplication`|3000|One application (client ID of an access token), all its users in one tenant together|
|`Window`|1 min|Both|
|`StrictRequests` · `StrictWindow`|10 · 1 min|Endpoints with `.RequireRateLimiting(ModeratoPolicies.StrictRateLimit)`: sign-up, uniqueness checks|

- So an application at its limit stops neither another application nor the user's own browser.
- `RequestsPerUser` and `RequestsPerApplication` are layered settings (ADR-0058): the platform admin changes them, a tenant can only lower them. `ISettingsWriter.ChangeAsync<RateLimitSettings>(layer, …)`; permissions: `RateLimitPermissions`.
- Not counted: the web app itself (its files, `/config.json`, the sign-in pages), so a reload at the limit still opens and the shell says when to try again; requests that match no endpoint, endpoints with the native `.DisableRateLimiting()`, health probes, and what is answered before the limits (sign-in, `/connect/*`, an unknown tenant). Local sign-in and client registration have limits of their own.
- `AddModeratoBearer()` with your own web app as client: set `WorkOriginOptions.Application` to its client ID, else all its users together count as one application.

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
12. `app.UseModeratoRateLimits()`: the user, the application and the tenant are known; before authorization, so refused calls count too
13. With `AddModeratoUnits()`: `app.UseModeratoUnitResolution()`: before authorization, so a permission is asked on the unit
14. `app.UseAuthorization()`
15. The sign-in package: `ISignInPipeline.UseAfterAuthorization(app)` ([sign-in requirements](Moderato.AspNetCore.Bff.SignInRequirements.md))
16. `app.UseModeratoIdempotency()`
17. With `AddModeratoBff()`: `app.MapModeratoBff()`, then the modules on `app.MapGroup("").RequireBffCsrfHeader()`
18. `.MapModules()` on the app, or on that group
19. With `AddModeratoUnits()`: `app.MapModeratoUnitBreadcrumb()`
20. `app.MapModeratoOpenApi()`
21. `app.MapModeratoHealthEndpoints()`

## Rules
- A sign-in package plugs into `UseModerato` through `ISignInPipeline` ([Moderato.AspNetCore.Endpoints](Moderato.AspNetCore.Endpoints.md)): middleware after authentication, its endpoints, the module group. One per host.
- Order and reasons: [api.md](../../dotnet-backend/references/api.md), Host pipeline.
