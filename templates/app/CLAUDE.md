# ModeratoApp

<What the app does, for whom.>

Moderato MODERATO_VERSION. Conventions come from the Moderato plugins (`.claude/settings.json`); don't derive them elsewhere.

## Choices
|Choice|Value|
|-|-|
|Hosting|<App Service / Container Apps / Functions>; background work in the web host (`Host:BackgroundWork`) or the worker host|
|Database|Azure SQL; one database, one schema per module|
|Migrations|FluentMigrator per module (`<Module>.Database.Migrations`), run by `src/ModeratoApp.Migrator` before the host starts (never at app start); expand → contract|
<!--#if (singleTenant) -->
|Multitenancy|none: one organisation (`--single-tenant`)|
<!--#else -->
<!--#if (tenantDb) -->
|Tenants|tenant module, in the database (id = GUID key, slug = readable name): `ITenants`, screens and API for the platform admin; `seed` creates the first ones|
<!--#else -->
|Tenants|`Moderato:MultiTenancy:Tenants` (id = GUID key, slug = readable name)|
<!--#endif -->
<!--#if (appUsers || authLocal) -->
|User scope|users per tenant, stored by the identity module (`UseUsersPerTenant()`)|
<!--#else -->
|User scope|the identity provider's users: the app stores none|
<!--#endif -->
|Multitenancy|tenant column; a request names its tenant by: TENANT_RESOLVERS (`Program.cs`)|
<!--#endif -->
|Identity provider · sign-in|<Entra ID> · <BFF>|
<!--#if (aiClients) -->
|AI clients (MCP)|`/mcp`, tools of the modules (`IModuleWithMcp`); own authorization server, clients and consent in `Program.cs`; tool list `src/ModeratoApp.Host/mcp/tools.json` (write: `MODERATO_WRITE_MCP_TOOLS=1 dotnet test --project tests/ModeratoApp.ConventionTests`)|
<!--#endif -->
|Languages|`languages.json` (base + extra), the only list; `locales/<language>.json` per module and feature (add a language: edit it, run `MODERATO_WRITE_LOCALES=1 dotnet test --project tests/ModeratoApp.ConventionTests`, translate)|
|Default time zone|<Europe/Brussels>|
|Tickets|<Azure Boards>, key <1234>|

## Modules
|Module|Responsibility|
|-|-|
|<Catalog>|<what it owns>|

## Commands
```bash
dotnet build                          # 0 warnings: warnings are errors
dotnet test                           # fast tests; slow ones (SQL Server) need -p:ModeratoSlowTests=true
eval "$(bash scripts/dev/start-sql.sh)"   # SQL Server (devcontainer or Docker host): sets MODERATO_TEST_SQL, the app's connection strings in its user secrets
dotnet run --project src/ModeratoApp.Migrator   # deploy step: migrates every database (creates them in Development)
<!--#if (signIn) -->
dotnet run --project tools/FakeOidc   # local sign-in: the fake OpenID Connect provider on http://localhost:5290 (personas.json)
<!--#endif -->
<!--#if (singleTenant) -->
dotnet new moderato-module -n <Module> --app ModeratoApp --single-tenant
<!--#else -->
dotnet new moderato-module -n <Module> --app ModeratoApp
<!--#endif -->
<!--#if (signIn) -->
dotnet new moderato-feature -n <UseCase> --module <Module> --aggregate <Aggregate> --kind command|query|get|lookup
<!--#else -->
dotnet new moderato-feature -n <UseCase> --module <Module> --aggregate <Aggregate> --kind command|query|get|lookup --allow-anonymous   # no sign-in (--auth none)
<!--#endif -->
pnpm install && pnpm api:generate     # frontend: after `dotnet build` wrote src/ModeratoApp.Host/openapi/ModeratoApp.Host.json
pnpm format | format:check                 # Prettier (printWidth 100) over src/web*, src/e2e
pnpm build | lint | typecheck | test | size      # turbo over src/web, src/web-api, src/e2e, src/web-features; `pnpm api:check` fails on a drifted API client
pnpm gen:feature --args <name> <Module>  # frontend feature package in src/web-features; then register it in src/web/src/features.ts
pnpm --filter @moderatoapp/web dev   # Vite dev server; proxies /bff and the API to https://localhost:7180
```

## Workflow
1. `feature/<ticket>-<summary>` from `develop`.
2. Generate, then implement with tests, in any order (the generated tests fail until you do, on purpose).
3. `/moderato-engineering:review` before the PR.
4. General feedback → `/moderato-engineering:framework-feedback`.

Security: `.github/workflows/security.yml` fails on high/critical; triage only in its suppression files (reason + expiry), see the security skill.

File-scoped project rules: `.claude/rules/*.md` with `paths` frontmatter.
