# ADR-0017: Devcontainer and local dependencies

Accepted · framework · 2026-12-10

Amendment decided 2026-12-16: base image on GHCR + caching (#13); Factory runtime: see [ModeratoFactory ADR-0001](https://github.com/moderato-dev/ModeratoFactory/blob/main/docs/adr/0001-factory-job-runtime.md); no Keycloak: fake OIDC provider as a process, see ADR-0036 (#100)

Amendment decided 2026-12-15 (#72, #84): no development secrets in git, see Dev secrets

## Context
- Every project needs one reproducible dev environment. A future AI harness runs it as an Azure Container Apps (ACA) Job: no privileged mode, so no Docker daemon; `linux/amd64`; Consumption max 4 vCPU / 8 GiB (2 / 4 in a Consumption-only environment); images ≤ 8 GB.
- The app needs SQL Server (EF Core, FluentMigrator, Hangfire), Keycloak (OIDC for the BFF) and optionally the Service Bus emulator. Messaging (in-process transport) and jobs (in-memory adapter) need nothing.
- Aspire AppHost starts its resources through a Docker daemon: not available in the devcontainer or the job.
- A job pays vCPU-seconds + GiB-seconds for its whole run, so capacity sized for a dependency is paid on every run.

### Measured
2026-12-10, Docker 26.1 (WSL2) on the host, image from `.devcontainer/Dockerfile`, unprivileged, `--init`.

|What|Value|
|-|-|
|Image without / with SQL Server|948 MB / 2.43 GB (gzip ≈ 377 / 924 MB)|
|SQL Server 2025 CU11 Developer, first start|6.5–8.7 s at 2 vCPU; 10.5–10.8 s at 1 vCPU|
|Restart (system databases exist)|6.6 s at 2 vCPU|
|SQL idle memory|≈ 450 MiB (also starts under a 1 GiB limit)|
|SQL under load (4 DBs × 400k rows, max server memory 768 MB)|≈ 790 MiB container peak|
|`CREATE` + `DROP DATABASE`|0.6–0.75 s|
|Small `webapi` + xUnit: restore, build, test|9 s, 695 MiB peak|
|Re-measured 2026-12-15 (Linux VM, 2 vCPU, classic builder): image with SQL Server|3.34 GB uncompressed (`docker images`)|
|`Moderato.slnx` (109 projects): build + 1,801 fast tests in the container|286 s, 2.85 GiB peak (cgroup `memory.peak`)|
|Same + 2,068 tests incl. slow ones on the in-image SQL Server (started in 8–9 s)|383 s, 3.06 GiB peak|
|Keycloak 26.4 `start-dev`|30 s at 1 vCPU, ≈ 550 MiB idle, 457 MB image (250 MB compressed)|
|`mssql/server:2025-latest` (sidecar image)|478 MB compressed|

### Cost
- Measured 2026-12-10 for the devcontainer-as-job option; current factory costs: [ModeratoFactory ADR-0002](https://github.com/moderato-dev/ModeratoFactory/blob/main/docs/adr/0002-factory-pricing-and-scaling.md).
- ACA Consumption, West Europe, Azure retail price API on 2026-12-10 (USD): $0.000034 per vCPU-s, $0.000004 per GiB-s; jobs bill the active rate from start to completion. Free grant per subscription per month: 180,000 vCPU-s, 360,000 GiB-s.
- Azure SQL Database serverless General Purpose Gen5, same source: $0.5739 per vCore-hour, at least 0.5 vCore billed while online, auto-pause after ≥ 15 min idle.

|Job size|Per second|30-min run|Runs in free grant|
|-|-|-|-|
|1 vCPU / 2 GiB|$0.000042|$0.076|100|
|2 vCPU / 4 GiB|$0.000084|$0.151|50|
|3 vCPU / 6 GiB|$0.000126|$0.227|33|
|4 vCPU / 8 GiB|$0.000168|$0.302|25|

### Where SQL Server comes from
|Option|Image pull|Job capacity|Extra per 30-min run|Cold start|Parallel runs|Maintenance|
|-|-|-|-|-|-|-|
|(i) In image, started on demand|+550 MB|+0.45–0.8 GiB, fits 2/4|$0 at 2/4 (+$0.038 if it forces 2.5/5)|+7–9 s, only when started|Isolated|apt package in our Dockerfile|
|(ii) Sidecar in the job|+478 MB, second image|Same: shares the replica's total|Same as (i)|Pulled and started every run|Isolated|Job template outside the repo; differs from local|
|(iii) Azure SQL serverless|0|0|≈ $0.22–0.43 (0.5–1 vCore × 45 min)|Resume from pause; slow `CREATE DATABASE`|Shared server|Network, identity, leaked databases|
|(iv) Not needed|0|0|0|0|n/a|None|

## Decision
### Devcontainer
- Every repo (framework, samples, `moderato-app` output) has `.devcontainer/devcontainer.json` + `Dockerfile`: one container, no compose form, no docker-in-docker or docker-outside-of-docker, no Docker CLI.
- Everything a harness needs (tools, env vars) is in the `Dockerfile`; a harness runs `docker build .devcontainer` and the image, without `devcontainer.json`. `devcontainer.json` only adds editor concerns: extensions, volumes, `init`, post-create. No devcontainer features: they need the devcontainer CLI.
- Base `ubuntu:24.04` (the only Ubuntu with SQL Server 2025 packages) + .NET SDK copied from `mcr.microsoft.com/dotnet/sdk:<exact version>` + Node LTS + pnpm via corepack (Node ≥ 25 no longer bundles corepack). Non-root user `dev`. No PowerShell.
- Same checkout on Windows and in the container: .NET output goes to `MODERATO_ARTIFACTS_PATH` (`UseArtifactsOutput`, mapped in `Directory.Build.props`); `node_modules` and NuGet packages live on named volumes.

### Test tiers
|Tier|Needs|Runs in|
|-|-|-|
|Domain, unit, convention, flow (in-process messaging, in-memory jobs)|Nothing|Everywhere|
|Integration (`WebApplicationFactory` + SQL Server)|`MODERATO_TEST_SQL`; database per test class, dropped after|Devcontainer, job, CI, host|
|E2E: real OIDC (Keycloak), Service Bus emulator, Playwright|Docker (compose)|Host, CI|

- `Moderato.Testing.Integration` resolves SQL Server in this order: `MODERATO_TEST_SQL` → Testcontainers when a Docker daemon answers → fail with a message naming `scripts/dev/start-sql.sh`. Never skip silently.
- Integration tests sign in with a test authentication scheme. Keycloak is not in the devcontainer.

### SQL Server: in the image by default, overridable
- The image contains SQL Server 2025 Developer edition + `sqlcmd`, not running. `eval "$(bash scripts/dev/start-sql.sh)"` starts it as `dev` (no privileges), caps max server memory to `MODERATO_SQL_MEMORY_MB` (768), generates a per-container `sa` password and exports `MODERATO_TEST_SQL`. Idempotent: ~40 ms when already running.
- A `MODERATO_TEST_SQL` set by the harness (sidecar, Azure SQL, host) wins; the script then starts nothing. Build arg `INSTALL_SQL_SERVER=false` gives the 948 MB image for such harnesses and for arm64.
- Developer edition: free, dev/test only, never production data (ADR-0006 holds).
- Job size: 2 vCPU / 4 GiB by default (also fits a Consumption-only environment). Raise it only after measuring the real solution.

### Aspire: dropped
- No AppHost, no Aspire hosting or client integration packages, no `aspire run` / `aspire publish`.
- Local dependencies on a Docker host: `compose.yaml` in the app repo with `sql`, `keycloak` (realm import), profile `servicebus` (emulator), profile `telemetry` (standalone Aspire Dashboard image as OTLP viewer). The app runs with `dotnet run`; settings come from appsettings and user secrets. A devcontainer on that host reaches them via `host.docker.internal`.
- `Moderato.ServiceDefaults` keeps OpenTelemetry (OTLP via the standard `OTEL_*` variables), health checks, log buffering, `ValidateOnBuild` and HTTP resilience. Service discovery goes.

### Dev secrets
- No secret in git, also no development one; the secret scanner has no exceptions.
- Avoid first: the BFF is a public client (PKCE) of the fake OIDC provider; Azure uses managed identities.
- One user secrets store per app, `dotnet-<solution name>` (`UserSecretsId` in `Directory.Build.props`), shared by all its projects.
- A secret two processes share: `builder.AddModeratoSharedSecret(key)` generates it into that store, only in Development. Any other environment fails to start without it.
- SQL Server: `start-sql.sh` generates the `sa` password (devcontainer: per container; Docker host: git-ignored `.env`, which compose reads natively) and writes the connection strings into the store.

## Rejected
|Alternative|Why|
|-|-|
|Docker-in-Docker or compose devcontainer|Impossible in ACA Jobs (no privileged mode); local and harness would differ|
|(ii) SQL sidecar as default|Same vCPU/GiB as (i), but pulled and started on every run, even when unused; job template outside the repo; local devcontainer would differ; whether a never-exiting sidecar blocks job completion is not verified|
|(iii) Azure SQL serverless as default|$0.22+ per run instead of $0; database per test class = a separately billed database each, slow to create; shared server; secrets and network|
|Keycloak in the image|+457 MB, 30 s start, ≈ 550 MiB idle for something integration tests replace with a test scheme|
|Keep Aspire AppHost|Needs a Docker daemon for its resources; extra packages and an orchestration layer next to compose (ADR-0006)|
|Aspire host-only|Two ways to run locally; plain compose also serves non-.NET users and CI|
|`devcontainers/dotnet:2-11.0` image or features|Ships SDK 11.0.100 and PowerShell (2.05 GB); its Ubuntu 26.04 has no SQL Server packages; features need the devcontainer CLI|

## Consequences
- Factory runtime: see [ModeratoFactory ADR-0001](https://github.com/moderato-dev/ModeratoFactory/blob/main/docs/adr/0001-factory-job-runtime.md) (ACA Jobs no longer assumed).
- Most agent runs need no SQL: 2 vCPU / 4 GiB, $0.151 per 30 minutes, 50 runs in the free grant.
- Integration runs add ~8 s and ≤ 0.8 GiB; no extra cost while 2 / 4 suffices. The image is 2.43 GB (≈ 924 MB pull): keep it in an in-region ACR.
- In-image SQL Server is amd64 only; arm64 hosts use Testcontainers or `MODERATO_TEST_SQL`.
- Measured 2026-12-15: the framework's full build and test run peaks at 3.06 GiB with SQL Server, so 2 vCPU / 4 GiB holds without the agent. Not measured yet: the agent's own memory on top, image pull time in ACA, sidecar completion.
- Service Bus emulator tests need a Docker host: `[Trait("Category", "servicebus")]`, run with `-p:ModeratoServiceBusTests=true` outside the devcontainer.
- SQL Server and SDK updates = rebuild the image; the SDK version is pinned in the base `Dockerfile` (`DOTNET_SDK_VERSION`) next to `global.json`.
- Base image (#13): one source, `src/devcontainer/Dockerfile`, published by `devcontainer-image.yml` as `ghcr.io/moderato-dev/moderato-devcontainer:<version>` (+ `:<commit sha>`), with SQL Server; no -nosql variant. Private while the framework is proprietary (pull with a read-only token). Repo `.devcontainer/Dockerfile` = `FROM` that tag + app-specific bits: the framework's follows `version.json`, the template's is `MODERATO_VERSION`, Ticketing's is bumped by Dependabot.
- Shared editor settings (extensions, `init`, `remoteUser`, post-create, host requirements, shared volumes) live in the image's `devcontainer.metadata` label; `devcontainer.json` keeps only the name and per-project volumes.
- Caches: `moderato-nuget` (NuGet packages) and `moderato-pnpm-store` volumes are shared by all Moderato apps (immutable per version); `MODERATO_ARTIFACTS_PATH` and `node_modules` are per-project volumes, never shared. Warm caches in the image only for the Factory (ModeratoFactory ADR-0001).
- To update: hosting and local-run docs, testing skill and checklist, `Moderato.Testing.Integration`, observability, templates (`compose.yaml`, devcontainer, no AppHost).
