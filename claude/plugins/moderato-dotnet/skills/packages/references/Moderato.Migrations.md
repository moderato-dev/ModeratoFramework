# Moderato.Migrations

Database migrations per module on FluentMigrator (ADR-0005): the runner with a history per module, and the frozen DDL of the framework tables the EF Core packages map. For `<M>.Database.Migrations` and the app's Migrator only; the host never references it (`HostConventions.HostLoadsNoMigrations`).

## Install
1. `<PackageReference Include="Moderato.Migrations" />` in `<M>.Database.Migrations` (next to a reference to `<M>.Domain.Shared`, never the DbContext).
2. One runner class per module, marked for the Migrator with `[assembly: ModuleMigrationsAssembly(typeof(<M>Migrations), <M>Names.ConnectionStringName)]`; the app's Migrator (`<App>.Migrator`) runs every marked module with the generated `ReferencedModuleMigrations.MigrateReferencedModules(...)` ([Moderato.Modularity.Generators](Moderato.Modularity.Generators.md)), the integration tests run the Migrator's code.

## Use
```csharp
// Banking.Database.Migrations/BankingMigrations.cs
[assembly: ModuleMigrationsAssembly(typeof(Banking.Database.Migrations.BankingMigrations), BankingNames.ConnectionStringName)]

public static void MigrateUp(string connectionString) =>
    ModuleMigrations.MigrateUp(connectionString, BankingNames.Schema, typeof(BankingMigrations).Assembly);

// The module's first migration: its own tables, then the framework's
Execute.Sql(OutboxTableScripts.CreateV1(SchemaName));
Execute.Sql(IdempotencyTableScripts.CreateV1(SchemaName));
```
Full migration: [example-infrastructure.md](../../dotnet-backend/references/example-infrastructure.md).

|Type|Meaning|
|-|-|
|`ModuleMigrations.MigrateUp(connectionString, schema, assembly, loggerFactory?)`|Applies every pending `[Migration]` of the assembly, with the history `<schema>.VersionInfo`; idempotent; logs the module and each applied migration. Runs of one module take turns: `sp_getapplock` on `Moderato.Migrations:<schema>` (session, own connection, `LockTimeout` 10 min, then `TimeoutException`)|
|`[assembly: ModuleMigrationsAssembly(migrations, connectionStringName)]`|Marks `<M>.Database.Migrations` for the Migrator's generated `MigrateReferencedModules`: it calls `migrations.MigrateUp(connectionString(connectionStringName), loggerFactory)`; an unmarked assembly is not run|
|`ModuleVersionTable(schema)`|FluentMigrator's `IVersionTableMetaData` for that history; owns the schema (creates it before the first migration)|
|`OutboxTableScripts.CreateV1(schema)`|Outbox, inbox and their HiLo sequence (`Moderato.EntityFrameworkCore.Outbox`); frozen|
|`IdempotencyTableScripts.CreateV1(schema)`|Idempotency records (`Moderato.EntityFrameworkCore.Idempotency`); frozen|
|`BffSessionStoreMigrations.MigrateUp(connectionString)`|The BFF session table `bff.Sessions` (layout of `dotnet sql-cache create`, [Moderato.AspNetCore.Bff.SqlServer](Moderato.AspNetCore.Bff.SqlServer.md)), history `bff.VersionInfo`; one line in the Migrator|

## Rules
- Scripts never change once shipped: a new layout is a new `V2` script and a new migration. Schemas must be plain identifiers (`ArgumentException` otherwise).
- Forward only (`Down` throws); expand → contract; the schema-vs-model test checks the scripts and migrations against the EF model ([data-access.md](../../dotnet-backend/references/data-access.md#migrations-adr-0005-fluentmigrator-per-module)).
