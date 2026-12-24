# <Project>

<What the app does, for whom.>

Moderato <x.y.z>. Conventions come from the Moderato plugins; don't derive them elsewhere.

## Choices
|Choice|Value|
|-|-|
|Hosting|<App Service / Functions>|
|Database|<Azure SQL / Table Storage / Cosmos serverless>|
|Migrations|FluentMigrator per module (`<Module>.Database.Migrations`), run by `src/<App>.Migrator` before the host starts (never at app start); expand → contract|
|Multitenancy|<none / db per tenant / tenant column>|
|Identity provider · sign-in|<Entra ID> · <BFF>|
|Languages|base <en>; <nl, fr>|
|Default time zone|<Europe/Brussels>|
|Tickets|<Azure Boards>, key <1234>|

## Modules
|Module|Responsibility|
|-|-|
|<Banking>|<Customers and accounts>|

## Commands
```bash
dotnet build                           # 0 warnings: warnings are errors
dotnet test                            # fast tests; slow ones (SQL Server) need -p:ModeratoSlowTests=true
eval "$(bash scripts/dev/start-sql.sh)"   # SQL Server (devcontainer or Docker host): sets MODERATO_TEST_SQL, the app's connection strings in its user secrets
dotnet run --project src/<App>.Migrator   # deploy step: migrates every database
pnpm install && pnpm turbo build
```

## Workflow
1. `feature/<ticket>-<summary>` from `develop`.
2. Generate, then implement with tests, in any order.
3. `/moderato-engineering:review` before the PR.
4. General feedback → `/moderato-engineering:framework-feedback`.

File-scoped project rules: `.claude/rules/*.md` with `paths` frontmatter.
