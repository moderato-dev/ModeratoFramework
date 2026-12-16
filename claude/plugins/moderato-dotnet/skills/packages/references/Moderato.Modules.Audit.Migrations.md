# Moderato.Modules.Audit.Migrations

The migrations of the audit module ([Moderato.Modules.Audit](Moderato.Modules.Audit.md)), for the app's Migrator: schema `audit`, its records with their search indexes and the module's inbox/outbox, history `audit.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Audit.Migrations" />` in `<App>.Migrator` (never in the host).
2. `AuditMigrations.MigrateUp(connectionString)` in the Migrator's `DatabaseMigrations.RunAsync`, after the app's modules.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
AuditMigrations.MigrateUp(ConnectionString(configuration, AuditConnectionStringName));
```

|Type|Meaning|
|-|-|
|`AuditMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending audit migrations · `audit`|
|`CreateAuditRecords`|Version 1 (`2026_03_01_0001`); public only because FluentMigrator finds exported migrations|

## Rules
- The schema matches the module's DbContext (tested with `SchemaAssert` in the module's tests); a changed layout ships as a new migration in this package.
