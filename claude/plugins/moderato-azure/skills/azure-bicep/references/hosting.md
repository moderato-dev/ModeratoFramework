# Hosting

|Profile|Backend|Data|Frontend|
|-|-|-|-|
|Stable, larger|App Service|Per project, often Azure SQL|Static Web App(s)|
|Small, ~€0/month|Container Apps, scale to zero|Table Storage / Cosmos serverless|Static Web App(s)|

- Container Apps run the same minimal APIs as App Service. Jobs: Hangfire adapter (`--jobs hangfire`, chosen in code outside Development and Testing) in the app; triggers once on Functions. Messaging: in-process while it is one app, Azure Service Bus (`--messaging azureservicebus`) when modules split.
- Background work, simple and cheap first (ADR-0044): small apps run it in the web host; heavy jobs → the worker host (`dotnet new moderato-app --worker`, its own Container App; web host `Host:BackgroundWork=Worker`, needs Service Bus + Hangfire); many or variable messages → scale the worker with KEDA on the Service Bus subscriptions. A module split: each service mounts its module, a gateway (YARP) or the BFF host routes the public `/api/<module>/{**rest}` to it, so the SPA keeps one origin (ADR-0028).
- Worker probes: the worker host answers `/health/live` and `/health/ready` (as the web host) on a TCP port when `Worker__HealthPort` is set (`WorkerHealthProbe`, no web server; ready = the checks tagged `ready`, 503 when unhealthy). Bicep: env `Worker__HealthPort=8080` and `probes` on the container: `Liveness` and `Readiness` type `HTTP`, port 8080, paths `/health/live` and `/health/ready`; set the readiness probe on the same port; without a port no probe runs. The worker registers one readiness check, `WorkerDatabaseCheck` (the `Default` connection string answers `SELECT 1`, else 503); more: `builder.Services.AddHealthChecks().AddReadinessCheck<TCheck>("name")` (`Moderato.ServiceDefaults`). Telemetry (OpenTelemetry metrics and logs of the Service Bus processors and Hangfire) stays on top. Copyable container fragment (a worker Container App, `template.containers[0]`):
```bicep
env: [{ name: 'Worker__HealthPort', value: '8080' }]
probes: [
  { type: 'Liveness', httpGet: { port: 8080, path: '/health/live' } }
  { type: 'Readiness', httpGet: { port: 8080, path: '/health/ready' } }
]
```
- The app's Migrator (`<App>.Migrator`, ADR-0005) runs before the new version starts, with an identity that may run DDL; the running app needs data rights only (`db_datareader` + `db_datawriter`; as `db_owner` it could change the audit). Either a pipeline step (`dotnet <App>.Migrator.dll`) or a Container Apps job (manual trigger, same image registry, started and awaited before the new revision); the framework bakes in neither. Give it the host's connection string names (same environment, DDL identity instead of the data identity); the app's FlowTests check the names match. Exit code 1 = a migration failed (the deploy stops).
- One origin by default: the host serves the SPA, `/api` and `/bff`. SPA on Static Web Apps: put a gateway in front (Front Door: `/api/*`, `/bff/*` → the host, the rest → static) to keep one origin. A separate API host (`api.<app>`) is not built (ADR-0028): only same-site (a subdomain of the app's domain, or the `SameSite=Strict` cookie is not sent), and it needs CORS with credentials for the SPA origin (`Moderato.ServiceDefaults` has no `AllowCredentials`), `credentials: 'include'` in the API client, a BFF `returnUrl` to the SPA origin, and the API origin in the SPA's `connect-src`.
- Central micro-frontend hosting: later.

## Local (ADR-0017)
- Devcontainer in every repo: one container, no Docker inside; SQL Server on demand (`eval "$(bash scripts/dev/start-sql.sh)"` sets `MODERATO_TEST_SQL`). No Aspire AppHost.
- `.devcontainer/Dockerfile` = `FROM ghcr.io/moderato-dev/moderato-devcontainer:<Moderato version>` + app-specific tools only; editor settings and shared NuGet/pnpm volumes come from the image. `devcontainer.json` keeps name and per-project volumes. Pulling the private image: `docker login ghcr.io` with a read-only token (`read:packages`).
- Docker host: `compose.yaml` of the app: `sql`, profile `servicebus` (emulator), profile `telemetry` (standalone Aspire Dashboard image as OTLP viewer). The app runs with `dotnet run` (sign-in: the fake OIDC provider, `dotnet run --project tools/FakeOidc`, ADR-0036); secrets in user secrets; `DefaultAzureCredential` for Azure resources.
- Tests: `MODERATO_TEST_SQL` → Testcontainers → fail; slow tests `-p:ModeratoSlowTests=true`. E2E with real OIDC and the Service Bus emulator: compose, on the host or in CI.
