# ADR-0005: Migrations: FluentMigrator per module

Accepted · backend · 2026-12-07

Amendment decided 2026-12-16: separate migrator + migrations projects, schema-vs-model test, expand/contract, runner-agnostic (#14)

## Context
- Migrations per module. EF designer files duplicate the model; many migrations → slow builds.
- Storage model may differ from domain model (ADR-0003).

## Options
|Option|Pro|Con / requirement|
|-|-|-|
|EF Core code-first|Generated, fast start|Periodic migration zero (squash to new baseline)|
|FluentMigrator / DbUp|Independent of the model|Database tests that verify schema vs storage model|

## Decision
- FluentMigrator, one runner and one version table per module (`<schema>.VersionInfo`, `OwnsSchema`), `Infrastructure.Database/Migrations/`; migrations are `[Migration(yyyy_MM_dd_nnnn)]` classes, forward only (`Down` throws).
- Framework tables come from frozen scripts: `OutboxTables.CreateScriptV1(schema)`, `IdempotencyTables.CreateScriptV1(schema)`, `AuditTables.CreateScriptV1()`; a changed layout ships as a V2 script.
- Migrations never run at app start. The host has a `migrate` command (`dotnet Host.dll migrate`: every module, the audit module, Hangfire's schema) that the deploy pipeline runs before the new version starts, with an identity that may run DDL; the running app needs data rights only. Integration tests run the same command once per test database.
- Why: the storage model differs from the domain model (ADR-0003), so EF-generated migrations would describe the wrong thing; DbContexts only map tables and never create them.

## Rejected
|Alternative|Why|
|-|-|
|EF Core code-first migrations|Designer files duplicate the model; many migrations slow builds; periodic migration zero; the DbContext is not the schema owner (storage rows, shadow columns, framework tables)|
|DbUp|Not trialled; FluentMigrator covers the need with a typed builder and per-module version tables|
|Migrate at app start|Needs DDL rights at runtime; races between instances; the OpenAPI build and `migrate` start `Program` without connection strings|

## Consequences
- Per module, run in CI against a real database (the integration fixture), combined with tenant data migrations.
- Database tests (integration) verify schema vs storage model; a wrong column fails the first test that touches it.
