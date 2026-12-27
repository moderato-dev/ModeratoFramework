# ADR-0005: Migrations: FluentMigrator per module

Accepted · backend · 2026-12-07

Amended 2026-12-27 (#543): the framework migrates and cleans its own tables.

Amended 2026-12-16 (#14): separate `<App>.Migrator` and `<M>.Database.Migrations` projects, framework scripts out of the EF packages, schema-vs-model test, expand → contract, runner-agnostic.

## Context
- Migrations per module. EF designer files duplicate the model; many migrations → slow builds.
- Storage model may differ from domain model (ADR-0003).

## Options
|Option|Pro|Con / requirement|
|-|-|-|
|EF Core code-first|Generated, fast start|Periodic migration zero (squash to new baseline)|
|FluentMigrator / DbUp|Independent of the model|Database tests that verify schema vs storage model|

## Decision
- FluentMigrator, one runner and one version table per module (`<schema>.VersionInfo`, owns the schema). Migrations live in their own project per module, `<M>.Database.Migrations` (sees `<M>.Domain.Shared`, never the DbContext); they are `[Migration(yyyy_MM_dd_nnnn)]` classes in a `Migrations/` folder, named `M_<yyyyMMdd>_<nnnn>_<Name>` after their version (a convention test guards it), forward only (`Down` throws). `Moderato.Migrations` holds the runner (`ModuleMigrations.MigrateUp`, `ModuleVersionTable`) and the frozen framework scripts.
- Framework tables (since #543 run by the framework, see the amendment) come from frozen scripts in `Moderato.Migrations`, not from the EF Core packages: `OutboxTableScripts.CreateV1(schema)`, `IdempotencyTableScripts.CreateV2(schema)` (V1: text tenant ids, ADR-0064); the audit module ships its own migrations (`Moderato.Modules.Audit.Migrations`: `AuditMigrations.MigrateUp`). A changed layout ships as a V2 script. The EF packages keep only the names they map.
- Amendment (#543): the framework tables (outbox, inbox, idempotency) are versioned by the framework, not by each module: `ModuleMigrations.MigrateUp(cs, schema, FrameworkTables.Outbox | FrameworkTables.Idempotency, assembly)` first brings them up to date in the module's schema, with their own history `<schema>.ModeratoVersionInfo`, then runs the module's migrations. They stay per module: the key, the message and the change share one transaction, and a module can have its own database. Tables a module's migration created are kept; an older layout (text tenant ids) is upgraded. Clean-up is on by default in every host (`Moderato:ModuleTables`): expired keys, inbox rows after 30 days. Why: a layout change needed a migration in every module, and nothing deleted expired keys.
- Migrations never run at app start. A separate console app `<App>.Migrator` migrates every database (each module, the audit module, Hangfire's schema) with an identity that may run DDL, before the new version starts; the host needs data rights only and loads no migrations (`HostConventions.HostLoadsNoMigrations`). Same code everywhere: `dotnet run --project src/<App>.Migrator` locally (creates a missing database in Development), the integration-test fixture runs its steps once per test database. Runs of one module take turns (`sp_getapplock` on `Moderato.Migrations:<schema>`); the Migrator logs what it applies, exits 1 on failure and stops between modules on Ctrl+C/SIGTERM.
- Amendment (#159): the Migrator calls a generated `ReferencedModuleMigrations.MigrateReferencedModules(...)` (Moderato.Modularity.Generators) instead of one hand-written line per module. It finds each module by `[assembly: ModuleMigrationsAssembly(typeof(<M>Migrations), <M>Names.Module)]` on its `<M>.Database.Migrations` assembly (convention `MigrationsAssemblyIsMarked`) and runs the modules in assembly-name order.
- Amendment (#208): the Migrator's plumbing is the framework's: `ModeratoMigrator.RunAsync(args, DatabaseMigrations.Configure)` (`Moderato.Migrations`) owns configuration, logging, signals, exit codes and creating a missing database in Development; the app's `Configure` only lists the steps (`.AddReferencedModules().AddAudit().AddHangfire()`), the fixtures run them with `ModeratoMigrator.MigrateAsync`. `AddReferencedModules()` and `AddHangfire()` are generated (a Hangfire package cannot reference `Moderato.Migrations` without reaching the host). Connection strings: `ConnectionStrings:<Module>`, else `Default`; authentication lives in the connection string (SqlClient: password, integrated, `Active Directory Managed Identity`), so no code per kind.
- Runner-agnostic: the Migrator is a plain executable/container image, exit code 0 = up to date, and reads the same connection string names as the host (Hangfire's schema when the app references Hangfire; #210). A pipeline step (`dotnet <App>.Migrator.dll`) and a container job (e.g. an Azure Container Apps job started before the new revision) are two documented ways to run it; neither is baked into the framework.
- Expand → contract: a release only adds (tables, nullable or defaulted columns, indexes); a drop or rename ships in a later release than the code that stops using the old shape, so the running version keeps working during and after the migration. Documented and reviewed only (data-access.md, review checklist); no automated check (owner, 2026-12-16).
- Schema-vs-model test: per DbContext, `SchemaAssert.MatchesModelAsync<TDbContext>(api.Services)` (`Moderato.Testing.Integration.EntityFrameworkCore`) compares the migrated test database with the EF Core model: tables, columns (store type, nullability, identity), primary keys, unique indexes, sequences (type, increment), and NOT NULL columns the model does not map. Not checked: non-unique indexes, foreign keys, check constraints, default values, collations, index filters. The module template generates it.
- Why: the storage model differs from the domain model (ADR-0003), so EF-generated migrations would describe the wrong thing; DbContexts only map tables and never create them. A separate executable keeps FluentMigrator and DDL rights out of the production host.

## Rejected
|Alternative|Why|
|-|-|
|EF Core code-first migrations|Designer files duplicate the model; many migrations slow builds; periodic migration zero; the DbContext is not the schema owner (storage rows, shadow columns, framework tables)|
|DbUp|Not trialled; FluentMigrator covers the need with a typed builder and per-module version tables|
|Migrate at app start|Needs DDL rights at runtime; races between instances; the OpenAPI build starts `Program` without connection strings|
|`migrate` command in the host|FluentMigrator and DDL code ship in the production assembly; one image needs both rights|

## Consequences
- Per module, run in CI against a real database (the integration fixture), combined with tenant data migrations.
- Drift between migrations and EF model fails the schema-vs-model test, before the first query that touches it.
- One more project per module and one per app; module wiring adds one `MigrateUp` line in the Migrator.
