# <Project>

<What the app does, for whom.>

Moderato <x.y.z>. Conventions come from the Moderato plugins; don't derive them elsewhere.

## Choices
|Choice|Value|
|-|-|
|Hosting|<App Service / Functions>|
|Database|<Azure SQL / Table Storage / Cosmos serverless>|
|Migrations|<EF code-first / FluentMigrator>|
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
dotnet build && dotnet test
aspire run
pnpm install && pnpm turbo build
```

## Workflow
1. `feature/<ticket>-<summary>` from `develop`.
2. Generate, then implement test-driven.
3. `/moderato-engineering:review` before the PR.
4. General feedback → `/moderato-engineering:framework-feedback`.

File-scoped project rules: `.claude/rules/*.md` with `paths` frontmatter.
