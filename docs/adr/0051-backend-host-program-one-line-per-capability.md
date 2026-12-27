# ADR-0051: Host Program.cs: one line per capability, UseModerato with a documented eject

Proposed · backend · 2026-12-20

## Context
- #207: the Ticketing host's `Program.cs` was 82 lines with `if (isBff)` four times; the pipeline order was copied into every host, the template and Banking.
- BFF or bearer was a runtime setting (`Host:Authentication`), yet it is known when the app is built (#210 chose adapters in code the same way).
- ADR-0042 levels: a level-2 package uses only its own family, so no `AspNetCore.*` package may compose `ServiceDefaults` and the others; only `Testing` did, to build a host as an app does.

## Decision
- **Package `Moderato.Hosting`** (family `Hosting`, level 2): like `Testing` it composes the level-2 integrations; only web hosts reference it.
- **`Program.cs`** = `builder.AddModeratoDefaults(cultures)` + one line per capability + `app.UseModerato()`:

|Capability|Line|
|-|-|
|Defaults|`AddModeratoDefaults(cultures)`: service defaults, auditing, localization, problems, endpoints, ETags, idempotency, OpenAPI conventions, current user|
|Rate limits (#260)|`AddModeratoRateLimits(...)`: how calls are counted, required, no default. Per user and per application, so after sign-in and tenant resolution. Ready-made shared counter: #439|
|Multi-tenancy|`builder.AddModeratoMultiTenancy(...)` with its tenant resolvers (`Moderato.AspNetCore.MultiTenancy`)|
|Sign-in|`builder.AddModeratoBff()` (+ package) or `builder.AddModeratoBearer()` or `Services.AddModeratoNoSignIn()`|

- **`UseModerato()`** builds the pipeline in its order for what was registered: tenant resolution when multi-tenancy is registered; the sign-in package through `ISignInPipeline` (`Moderato.AspNetCore.Endpoints`): middleware after authentication, its endpoints, the module group. `beforeAuthentication` takes the app's own middleware there (the frontend).
- **Eject**: the package page `Moderato.Hosting.md`, "What UseModerato does", lists exactly the public calls in order; a test compares it with the code. Ejecting = paste the list in place of `UseModerato()`.
- **Template**: `--api-auth bff|bearer` (default `bff`; bearer only with `--auth fake|oidc`) writes the sign-in line and its package. `Host:Authentication` goes.

- **Amendment (#536): one line per part.** With every option on, one line per capability was 175 lines in the template. `Program.cs` has one line per part; each part is a file in the host's `Setup/` with its capability lines:

|Part|Holds|
|-|-|
|`AddPlatform()`|Defaults, rate limits, multi-tenancy, units, messaging, jobs, frontend|
|`AddSignIn()`|Tenant and identity module, BFF or bearer, AI clients|
|`Add<App>Modules()`|The app's modules (`AddReferencedModules()`), its own services; `Map<App>()` its own endpoints|
|`AddModeratoModules()`|Settings, audit, mail, OpenAPI documents. Last: the audit reads the registered modules, the documents need every module|

## Rejected
|Alternative|Why|
|-|-|
|Runtime switch `Host:Authentication`|Both packages always referenced, four `if`s; the choice is known at build time|
|`Moderato.Hosting` references `Moderato.AspNetCore.Bff`|A bearer host would carry the OIDC and Negotiate handlers; only the chosen package is referenced (#210)|
|Template-owned `HostPipeline.cs`|Copied per app, drifts; the framework owns the order|
|One file with all registrations next to `Program.cs`|Moves the long file, does not split it|
|`IStartupFilter` per capability|Runs around the whole pipeline: cannot place middleware after authentication|

## Consequences
- `scripts/lib/packages.mjs`: `Hosting` may compose level 2 (with `Testing`); `Moderato.Hosting` in the level tests.
- Hosts: template, Ticketing, Banking call `UseModerato()`; Banking snippet `host-one-line-per-capability` in `api.md`.
- `moderato-app.schema.json`: `apiAuth`. Not breaking: the separate `Add*`/`Use*` calls stay public (the eject); an app adopts by replacing its `Program.cs` lines.
- A single-tenant switch in the template stays open (ADR-0042, open question): the template always writes `AddModeratoMultiTenancy(...)`.
