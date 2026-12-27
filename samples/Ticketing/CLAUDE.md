# Ticketing

Ticketing for event organisers (tenants `acme-events`, `globex-live`): halls with seating, performances with price lists, seat holds and orders, payments at a PSP. Moderato sample app.

Moderato 0.0.0-dev (local packs until the first release, #77). Conventions come from the Moderato plugins (`.claude/settings.json`); don't derive them elsewhere.

## Choices
|Choice|Value|
|-|-|
|Hosting|<App Service / Container Apps / Functions>|
|Database|Azure SQL; one database, one schema per module|
|Migrations|FluentMigrator per module (`<Module>.Database.Migrations`), run by `src/Ticketing.Migrator` before the host starts (never at app start); expand → contract|
|Multitenancy|tenant column; tenants (id = GUID key, slug = readable name) in the tenant module; an organiser creates one with `POST /api/sign-up` (`src/Ticketing.Host/SigningUp/`)|
|Identity provider · sign-in|<Entra ID> · <BFF>|
|App users|identity module, one per tenant; roles managed in the app (`ManageRoles`), fixed ones in `src/Ticketing.Host/Roles/`, admins add their own|
|AI clients (MCP)|`/mcp`, tools of the modules (`IModuleWithMcp`); own authorization server, clients, permission groups and consent in `src/Ticketing.Host/Setup/SignIn.cs`; tool list `src/Ticketing.Host/mcp/tools.json` (write: `MODERATO_WRITE_MCP_TOOLS=1 dotnet test --project tests/Ticketing.ConventionTests`)|
|Languages|`languages.json` (base + extra), the only list; `locales/<language>.json` per module and feature|
|Default time zone|Europe/Brussels|
|Tickets|<Azure Boards>, key <1234>|

## Modules
|Module|Responsibility|
|-|-|
|Catalog|halls (zones → rows → seats), performances (schedule, price list per zone × ticket type, on sale → cancelled/completed)|
|Reservations|seatings per performance on sale (free/held/sold, demand price levels), orders (hold 15 min → checkout → paid/cancelled/expired), discount codes (`src/Reservations/README.md`)|
|Payments|one payment per order at the PSP (FakePsp locally): pending → succeeded/failed/cancelled → refunded, signed webhook, refunds (`src/Payments/README.md`)|

## Commands
```bash
dotnet build                          # 0 warnings: warnings are errors
dotnet test                           # fast tests; slow ones (SQL Server) need -p:ModeratoSlowTests=true
dotnet test --project tests/Ticketing.FlowTests -p:ModeratoSlowTests=true   # the flows through all modules; + -p:ModeratoServiceBusTests=true and MODERATO_TEST_SERVICEBUS: on the Service Bus emulator + Hangfire
eval "$(bash scripts/dev/start-sql.sh)"   # SQL Server (devcontainer or Docker host): sets MODERATO_TEST_SQL, the app's connection strings in its user secrets
dotnet run --project src/Ticketing.Migrator   # deploy step: migrates every database
dotnet run --project src/Ticketing.Host -- seed      # local demo data (after the Migrator): 2 tenants × hall, 2 performances on sale, codes
dotnet run --project tools/FakePsp                   # the stand-in PSP on http://localhost:5280 (not a module)
dotnet run --project tools/FakeOidc                  # the local identity provider on http://localhost:5290 (personas.json; no Keycloak)
node scripts/e2e/run.mjs --affected                  # E2E-fast for the areas a change touches (after every ticket); all: no option
SQL_PORT=14333 bash scripts/dev/start-sql.sh   # Docker host: SQL Server on another host port when 1433 is taken
dotnet new moderato-module -n <Module> --app Ticketing
dotnet new moderato-feature -n <UseCase> --module <Module> --aggregate <Aggregate> --kind command|query|get|lookup
pnpm install && pnpm api:generate && pnpm -r run generate   # API client (src/web/api) + message types: after `dotnet build` wrote src/Ticketing.Host/openapi/<module>.json
pnpm format | format:check                 # Prettier (printWidth 100) over src/web
pnpm build | lint | typecheck | test | size      # turbo over src/web; `pnpm api:check` fails on a drifted API client
pnpm gen:feature --args <name> <Module>  # frontend feature package in src/web/features; then register it in src/web/app/src/features.ts
pnpm --filter @ticketing/web dev   # Vite dev server; proxies /bff and the API to https://localhost:7180
```

## Workflow
1. `feature/<ticket>-<summary>` from `develop`.
2. Generate, then implement with tests, in any order (the generated tests fail until you do, on purpose).
3. `/moderato-engineering:review` before the PR.
4. General feedback → `/moderato-engineering:framework-feedback`.

File-scoped project rules: `.claude/rules/*.md` with `paths` frontmatter.
