# ADR-0044: Module edges, hosts and route prefixes

Proposed · backend · 2026-12-16

## Context
- Async work should be able to leave the web process; modules plug into web hosts, worker hosts and later services or serverless (#18).
- Hosting is chosen per app, starting simple and cheap: one process; heavy jobs → a worker; many or variable requests → KEDA (owner, 2026-12-15).
- Routes: modules mapped themselves at `/<module>`; the URL must separate API and frontend, and a microservice split must keep the public paths (owner, 2026-12-16, #34, #73).

## Decision
- Module = core + edges. Core: `IModule.Install` registers everything every host needs: handlers, database, and the declarations of messaging (publications, subscriptions) and jobs. Edges: what a host serves from the module.
  - Web edge: `IModuleWithEndpoints.MapEndpoints` (`Moderato.AspNetCore.Endpoints`), called only by a web host (`MapModules`).
  - Worker edge: the subscriptions and jobs the core declares; a host runs them when its adapters receive (`AzureServiceBusOptions.IsReceivingEnabled`, `HangfireJobsOptions.IsServerEnabled`, in-memory `IsWorkerEnabled`).
  - More edges (functions, gRPC): an edge package adds an `IModuleWith<Edge>` interface and the host that calls it; `IModule` does not change.
- Hosts: the web host (`<App>.Host`) and the optional worker host (`<App>.Worker`, `dotnet new moderato-app --worker`, generic host, no HTTP). Both call `builder.AddAppComposition(HostKind)` of `<App>.Composition`: one list of modules and adapters for every host.
- Background work: `Host:BackgroundWork` = `InProcess` (default, the web host runs it) or `Worker` (the web host only sends and enqueues). A worker needs Azure Service Bus and Hangfire; a host with a worker and in-process adapters fails at start.
- Routes: a module maps only relative routes; the host mounts each module with `MapGroup`: default `/api/<module in kebab-case>`; framework modules, marked `IFrameworkModule` (`Moderato.Modularity`), `/api/moderato/<module>` (the audit module: `/api/moderato/audit`). `Moderato:Modules:<moduleName>:RoutePrefix` overrides one module (empty = root). App modules cannot mount at or under `/api/moderato`; two modules on the same or a nested prefix stop the host. A module links to its own endpoints by route name (`CreatedAtRoute`), never by a written path.
- Microservice split: each service mounts its module (at root or the same prefix); a gateway (YARP) or the BFF routes the same public paths.

## Rejected
|Alternative|Why|
|-|-|
|`IModuleWithWorker.AddWorker(...)` with subscriptions and jobs|The web host needs the job registrations to enqueue and the topology to publish; the declaration belongs to the core, only the runner differs per host|
|Worker = the web host started with a `worker` command|One image, but no separate project to scale or deploy as the issue asks; the web pipeline's dependencies come along|
|Worker with its own `AddModule` lines|A module missing there leaves its Service Bus subscription without a consumer; one composition prevents it|
|Modules choose their own prefix|A split or a second app cannot move them; the host owns the URL space|
|`app.MapGroup("/api").MapModules()` in every host|Every host repeats it; framework modules would not get their own segment|
|Framework module = name starting with `moderato`|A naming accident decides the URL space; the audit module (`audit`) would not qualify|

## Consequences
- Every route and test gains `/api`; the SPA fallback no longer competes with module routes (ADR-0028 amended).
- Apps get one more class library (`<App>.Composition`); the worker project only with `--worker`.
- The idempotency fingerprint contains the mounted route: changing a prefix starts new keys.
- Open with #34: SPA fallback simplification, generated clients, Ticketing sample routes, separate API host option.
