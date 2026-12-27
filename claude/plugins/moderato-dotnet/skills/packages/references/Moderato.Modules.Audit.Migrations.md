# Moderato.Modules.Audit.Migrations

The migrations of the audit module ([Moderato.Modules.Audit](Moderato.Modules.Audit.md)), for the app's Migrator: schema `audit`, its records with their search indexes and the module's inbox/outbox, history `audit.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Audit.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddAudit()` in the Migrator's `DatabaseMigrations.Configure`, after the app's modules.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddAudit();   // ConnectionStrings:Audit, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddAudit(connectionStringName = "Audit")`|The audit migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`AuditMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending audit migrations · `audit`|
|`M_20260301_0001_CreateAuditRecords`|Version 1 (`2026_03_01_0001`); public only because FluentMigrator finds exported migrations|
|`M_20261224_0004_AddAuditRecordParentScopeIndex`|Index for what followed from an action|
|`M_20261224_0001_AddAuditRecordOrigin`|Origin columns and extensions; older records keep `NULL`|
|`M_20261224_0003_AddAuditRecordSystemActor`|System actor and who triggered it (`2026_12_24_0003`); older records keep `NULL`|
|`M_20261226_0001_SplitAuditRecordsByMonth`|A period per month, append-only (`2026_12_26_0001`). Existing records move along in one transaction; the table is locked meanwhile (2 million records: under 2 minutes, plus room for a second copy), new records wait in the outbox of their module|

## Rules
- The schema matches the module's DbContext (tested with `SchemaAssert` in the module's tests); a changed layout ships as a new migration in this package.
