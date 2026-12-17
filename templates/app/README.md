# ModeratoApp

A [Moderato](https://github.com/YOUR-ORG/moderato) modular monolith: .NET host, modules as vertical slices.

## Run
```bash
dotnet build                      # also writes src/ModeratoApp.Host/openapi/ModeratoApp.Host.json: commit it
eval "$(bash scripts/dev/start-sql.sh)"   # devcontainer. Docker host: docker compose up -d
dotnet run --project src/ModeratoApp.Migrator
dotnet run --project src/ModeratoApp.Host
```
Health: `GET /health/live` and `/health/ready`. Settings: `appsettings.json`; connection strings in `appsettings.Development.json`
(`Default` for every database that has none of its own, plus `Audit` and `Jobs`).

Devcontainer: `.devcontainer/Dockerfile` builds `FROM` the Moderato base image at this app's Moderato version; add app tools below it. The image is private: `docker login ghcr.io` with a read-only token (`read:packages`) first.

## Frontend
`src/js` is a pnpm workspace (React, Vite, Turborepo): `apps/web` and one package per feature in `features/`.
```bash
dotnet build                      # writes the OpenAPI document the client is generated from
pnpm install
pnpm api:generate                 # src/js/apps/web/src/api/schema.gen.ts; `pnpm api:check` fails on drift
pnpm build                        # then dotnet run serves src/js/apps/web/dist (Host:FrontendPath, else wwwroot)
pnpm --filter @moderatoapp/web dev   # dev server: /bff and the API are proxied to https://localhost:7180
pnpm gen:feature --args <name>    # new feature package; register it in apps/web/src/features.ts and add the dependency
```
The host answers every GET outside `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar` that matched no endpoint with `index.html` (a client-side route); those paths keep their 404.

## Sign-in
`Host:Authentication` = `Bff` (default) or `JwtBearer` (`Authentication:Schemes:Bearer`, for a frontend hosted elsewhere).
- BFF (Moderato.AspNetCore.Bff): the frontend navigates to `/bff/login`, reads `/bff/user` and calls the API on this host with the
  `__Host-bff` session cookie and `X-CSRF: 1`. Settings in `Moderato:Bff`; the identity provider's roles map to permissions in
  `Moderato:Bff:RolePermissions` (replace the `example.*` placeholders with your modules' permissions).
- Locally: `docker compose --profile keycloak up -d`, then `dotnet run --project src/ModeratoApp.Host` and open
  `https://localhost:7180/bff/login` (Keycloak admin: http://localhost:8080, admin/admin).

|Realm `moderatoapp`|Value|
|-|-|
|Users (password = name)|`acme`: `alice` (`admin`), `carol` (`viewer`) · `globex`: `bob` (`viewer`), `dave` (`admin`). A convention test keeps tenants and roles equal to the host's configuration|
|Client `moderatoapp-bff`|Confidential, code flow + PKCE (S256); redirect `https://localhost:7180/bff/signin-oidc`, post-logout `…/bff/signout-callback-oidc`|
|Client `moderatoapp-api`|Public, password grant: bearer tokens for local tools (`JwtBearer`)|
|ID token|`realm_access.roles` and `tenant_id` (user attribute)|

The client secret in `appsettings.Development.json` is the local realm's (dev only). Other environments: `Moderato:Bff:ClientSecret`
from Key Vault or user secrets, never in a committed file. Register the two redirect URIs of every environment at the identity provider.

## Test
```bash
dotnet test                       # domain and convention tests: nothing needed
dotnet test -p:ModeratoSlowTests=true   # + integration and flow tests (tests/ModeratoApp.FlowTests: flows across modules): MODERATO_TEST_SQL or Docker
```
`MODERATO_TEST_SQL` is a server-level connection string; the devcontainer sets it with `start-sql.sh`.

## Migrate
`src/ModeratoApp.Migrator` migrates every database before the new version of the host starts, with an identity that may run DDL (the host needs data rights only). Each module has its own version table. In Development (`dotnet run --project src/ModeratoApp.Migrator`) it creates a database that is missing; elsewhere the database is the infrastructure's. Any runner that starts a process or a container runs it: a pipeline step (`dotnet ModeratoApp.Migrator.dll`) or a container job (e.g. an Azure Container Apps job) before the host's new revision. Schema changes go expand → contract: add first, drop or rename only in a later release than the code that stops using it.

`dotnet run --project src/ModeratoApp.Host -- seed` (after the Migrator) runs `Seeding/DemoData.cs`: empty, fill it with demo data through the modules' use cases (idempotent, tenant by tenant).

## Hosts
Each host registers its own modules and adapters in its `AppModules.cs` (`Program.cs` calls `builder.AddAppModules()`).
`builder.AddReferencedModules()` there adds every module the host references (generated at compile time: `AppModules.g.cs`);
a host that runs a subset: copy the generated lines in place of the call and delete the others (a convention test checks that
every subscription and job still has a host). `src/ModeratoApp.Host` is the web host (settings: `HostSettings.cs`); modules are mounted at `/api/<module>` (`Moderato:Modules:<moduleName>:RoutePrefix` overrides one).
Background work (subscriptions, jobs) runs in the web host by default. Heavy jobs: generate with `--worker` (`src/ModeratoApp.Worker`,
its own `AppModules.cs`, no HTTP), set `Host:BackgroundWork=Worker`, `Host:MessagingTransport=AzureServiceBus` and `Host:JobsAdapter=Hangfire`
in the web host, and run the worker as its own process (`dotnet run --project src/ModeratoApp.Worker`; emulator: `docker compose --profile servicebus up -d`).

## Add
```bash
dotnet new moderato-module -n Catalog --app ModeratoApp        # in this folder; the hosts and the Migrator pick it up
dotnet new moderato-feature -n AddProduct --module Catalog --aggregate Product --kind command
```
Moderato packages come from GitHub Packages (`nuget.config`, `.npmrc`; ADR-0013): set `MODERATO_PACKAGES_TOKEN` (a classic PAT with `read:packages`) locally and as a secret pipeline variable. Generated with a local feed: switch the `moderato` source to GitHub Packages and remove its `globalPackagesFolder` before the first commit.
`azure-pipelines.yml`: build, fast and slow tests, OpenAPI drift, frontend checks; Chromatic, SonarQube and Aikido present but disabled.
