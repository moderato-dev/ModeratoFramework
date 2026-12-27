# Moderato.Migrations

Database migrations per module on FluentMigrator (ADR-0005): the app's Migrator (`ModeratoMigrator`), the runner with a history per module, and the framework tables (outbox, inbox, idempotency) in the schema of each module. For `<M>.Database.Migrations` and the app's Migrator only; the host never references it (`HostConventions.HostLoadsNoMigrations`). The Migrator is schema only: no app services, no use cases; demo data is the host's `seed` command (#208).

## Install
1. `<PackageReference Include="Moderato.Migrations" />` in `<M>.Database.Migrations` (next to a reference to `<M>.Domain.Shared`, never the DbContext).
2. One runner class per module, marked for the Migrator with `[assembly: ModuleMigrationsAssembly(typeof(<M>Migrations), <M>Names.Module)]`; the app's Migrator (`<App>.Migrator`) adds every marked module with the generated `migrator.AddReferencedModules()` ([Moderato.Modularity.Generators](Moderato.Modularity.Generators.md)), the integration tests run the Migrator's steps.

## Use
```csharp
// <App>.Migrator/Program.cs: the whole Migrator
internal static class Program
{
    public static Task<int> Main(string[] args) => ModeratoMigrator.RunAsync(args, DatabaseMigrations.Configure);
}

// <App>.Migrator/DatabaseMigrations.cs: the steps, in order; public for the test fixtures
public static void Configure(MigratorBuilder migrator) => migrator
    .AddReferencedModules()   // generated: one step per marked <M>.Database.Migrations
    .AddAudit()               // Moderato.Modules.Audit.Migrations
    .AddHangfire();           // generated when the Migrator references Moderato.Jobs.Hangfire

// Test fixture (ApiFixture.MigrateAsync): the same steps against the test database
ModeratoMigrator.MigrateAsync(MigrationConfiguration(connectionString), DatabaseMigrations.Configure, ct);

// Banking.Database.Migrations/BankingMigrations.cs
[assembly: ModuleMigrationsAssembly(typeof(Banking.Database.Migrations.BankingMigrations), BankingNames.Module)]

public static void MigrateUp(string connectionString) =>
    ModuleMigrations.MigrateUp(
        connectionString,
        BankingNames.Module,
        FrameworkTables.Outbox | FrameworkTables.Idempotency,   // what the DbContext maps
        typeof(BankingMigrations).Assembly);

// Only a module that ever stored text tenant ids: varchar "acme" → the GUID of tenant "acme" (ADR-0064)
[Migration(2026_12_23_0001, "banking: tenant ids become GUIDs")]
public sealed class M_20261223_0001_ConvertTenantIds() : TenantIdMigration(BankingNames.Module);
```
Full migration: [example-infrastructure.md](../../dotnet-backend/references/example-infrastructure.md).

|Type|Meaning|
|-|-|
|`ModeratoMigrator.RunAsync(args, configure)`|The process: `Host.CreateApplicationBuilder(args)` (appsettings, environment variables, user secrets, command line), console logging, Ctrl+C and SIGTERM stop between steps. Exit code 0: every database is up to date; 1: a migration failed, a connection string is missing, or the run was stopped. Development: creates a missing database first|
|`ModeratoMigrator.MigrateAsync(configuration, configure, ct, isCreatingMissingDatabases?, loggerFactory?)`|The steps without the process (test fixtures); a missing database is created only with `isCreatingMissingDatabases` (a deployed database is the infrastructure's)|
|`ModeratoMigrator.ConnectionString(configuration, name)`|`ConnectionStrings:<name>`, else `ConnectionStrings:Default`, else `InvalidOperationException` naming both|
|`MigratorBuilder.Add(connectionStringName, migrate)`|One step: `migrate(connectionString, loggerFactory)` or the async form with a `CancellationToken`. `AddBffSessions()`: the BFF session tables in `Default`. `AddAudit()` · `AddFiles()` · `AddIdentity(hasUsersPerTenant)` (+ [`AddFirstAdmin`](Moderato.Modules.Identity.md#first-admin-local-accounts-only)) · `AddTenants()`: the framework modules (their `*.Migrations` packages)|
|`ModuleMigrations.MigrateUp(connectionString, schema, tables, assembly, loggerFactory?, tags?)`|First the framework `tables`, then every pending `[Migration]` of the assembly (none yet is fine for a module with framework tables), with the history `<schema>.VersionInfo` (one marked `[Tags("x")]` only when `tags` has `x`: columns only some apps need); idempotent; logs the module and each applied migration. Runs of one module take turns: `sp_getapplock` on `Moderato.Migrations:<schema>` (session, own connection, `LockTimeout` 10 min, then `TimeoutException`). One statement may take an hour|
|`[assembly: ModuleMigrationsAssembly(migrations, connectionStringName)]`|Marks `<M>.Database.Migrations` for the Migrator's generated `AddReferencedModules()`: one step `migrations.MigrateUp` in the database `connectionStringName`; an unmarked assembly is not run|
|`ModuleVersionTable(schema)`|FluentMigrator's `IVersionTableMetaData` for that history; owns the schema (creates it before the first migration)|
|`FrameworkTables`|`Outbox` (outbox and inbox), `Idempotency`, or `None`: created and upgraded in the module's schema, history `<schema>.ModeratoVersionInfo`. Tables a module created itself stay, with their rows; text tenant ids in them become GUIDs. A table a module starts to use later is created then|
|`OutboxTableScripts.CreateV1(schema)`|Outbox, inbox and their HiLo sequence, frozen; `MigrateUp` runs it, a module's migration does not|
|`IdempotencyTableScripts.CreateV2(schema)`|Idempotency records, frozen; the same. `CreateV1`: the layout with text tenant ids|
|`FileTableScripts.CreateV1(schema)`|File records (`Moderato.Files.EntityFrameworkCore`), for the module that keeps them; frozen|
|`TenantIdMigration(schema)`|Base of a module migration, one transaction: every text column `TenantId` of the schema becomes `uniqueidentifier` (indexes, primary key and unique constraints rebuilt), waiting outbox messages and idempotency records follow. Reads slug → id from the Migrator's `Moderato:MultiTenancy:Tenants`, only when old rows exist; a text without a tenant stops it and changes nothing. A foreign key on `TenantId` is not handled: override `Up`|
|`BffSessionStoreMigrations.MigrateUp(connectionString)`|The BFF session tables: `bff.Sessions` (layout of `dotnet sql-cache create`) and `bff.UserSessions` ( [Moderato.AspNetCore.Bff.SqlServer](Moderato.AspNetCore.Bff.SqlServer.md)), history `bff.VersionInfo`; in the Migrator: `.AddBffSessions()`|

## Connection strings
- One per database: `ConnectionStrings:<Module>` (the module name, `<M>Names.Module`; case does not matter; `Audit`, `Identity`, `Tenants`, `Jobs` for the framework), else `ConnectionStrings:Default`. One database for the whole app: only `Default`. The host reads the same names: every registration passes the fallback (`UseHangfire("Jobs", fallbackName: "Default")`, `UseSqlServerConnectionString("Audit", fallbackName: "Default")`).
- Authentication is part of the connection string, native to SqlClient; no code per kind:

|Runner|Connection string|
|-|-|
|Local, SQL login|`Server=localhost,1433;Database=app;User Id=sa;Password=…;TrustServerCertificate=True`|
|Windows, domain account|`Server=sql01;Database=app;Integrated Security=true`|
|Azure (pipeline, Container Apps job) with a managed identity|`Server=tcp:<server>.database.windows.net;Database=app;Authentication=Active Directory Managed Identity;User Id=<client id of a user-assigned identity>`|

- The runner supplies them as environment variables (`ConnectionStrings__Catalog`) or from Key Vault; never in a committed appsettings file; locally `start-sql.sh` writes `Default` into the user secrets.
- The Migrator's identity needs DDL and data rights (`db_ddladmin` + `db_datareader` + `db_datawriter`, or `db_owner`): it creates the schemas and tables and writes `<schema>.VersionInfo` and `.ModeratoVersionInfo`. The host's identity needs data rights only (`db_datareader` + `db_datawriter`); as `db_owner` the audit is no longer append-only. Creating a missing database (Development only) needs `CREATE DATABASE` on the server.

## Rules
- Scripts never change once shipped: a new layout is a new `V2` script and a new migration, for the framework tables in this package , once for all modules. Schemas must be plain identifiers (`ArgumentException` otherwise).
- Forward only (`Down` throws); expand → contract; the schema-vs-model test checks the scripts and migrations against the EF model ([data-access.md](../../dotnet-backend/references/data-access.md#migrations-adr-0005-fluentmigrator-per-module)).
