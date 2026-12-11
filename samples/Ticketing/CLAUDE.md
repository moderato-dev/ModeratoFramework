# Ticketing

Ticketing for event organisers (tenants `acme-events`, `globex-live`): halls with seating, performances with price lists, later sales. Moderato sample app.

Moderato 0.1.0. Conventions come from the Moderato plugins (`.claude/settings.json`); don't derive them elsewhere.

## Choices
|Choice|Value|
|-|-|
|Hosting|<App Service / Container Apps / Functions>|
|Database|Azure SQL; one database, one schema per module|
|Migrations|FluentMigrator, run by `dotnet run --project src/Ticketing.Host -- migrate` (never at app start)|
|Multitenancy|tenant column; tenants in `Moderato:MultiTenancy:Tenants`|
|Identity provider · sign-in|<Entra ID> · <BFF>|
|Languages|base en; nl (`locales/*.json` per module)|
|Default time zone|Europe/Brussels|
|Tickets|<Azure Boards>, key <1234>|

## Modules
|Module|Responsibility|
|-|-|
|Catalog|halls (zones → rows → seats), performances (schedule, price list per zone × ticket type, on sale → cancelled/completed)|
|Reservations|seatings per performance on sale (free/held/sold, demand price levels), orders (hold 15 min → checkout → paid/cancelled/expired), discount codes; Payments' handlers ready (`src/Reservations/README.md`)|

## Commands
```bash
dotnet build                          # 0 warnings: warnings are errors
dotnet test                           # fast tests; slow ones (SQL Server) need -p:ModeratoSlowTests=true
eval "$(bash scripts/dev/start-sql.sh)"   # devcontainer: SQL Server on demand, sets MODERATO_TEST_SQL
dotnet run --project src/Ticketing.Host -- migrate   # deploy step: migrates every database
dotnet new moderato-module -n <Module> --app Ticketing
dotnet new moderato-feature -n <UseCase> --module <Module> --aggregate <Aggregate> --kind command|query
pnpm install && pnpm api:generate     # frontend: after `dotnet build` wrote src/Ticketing.Host/openapi/Ticketing.Host.json
pnpm build | lint | typecheck | test | size      # turbo over src/js; `pnpm api:check` fails on a drifted API client
pnpm gen:feature --args <name>        # frontend feature package in src/js/features; then register it in apps/web/src/features.ts
pnpm --filter @ticketing/web dev   # Vite dev server; proxies /bff and the API to https://localhost:7180
```

## Workflow
1. `feature/<ticket>-<summary>` from `develop`.
2. Generate, then implement test-driven (the generated tests fail first, on purpose).
3. `/moderato-engineering:review` before the PR.
4. General feedback → `/moderato-engineering:framework-feedback`.

File-scoped project rules: `.claude/rules/*.md` with `paths` frontmatter.
