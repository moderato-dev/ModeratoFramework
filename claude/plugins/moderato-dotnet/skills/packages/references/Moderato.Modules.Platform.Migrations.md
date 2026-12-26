# Moderato.Modules.Platform.Migrations

The migrations of the platform module ([Moderato.Modules.Platform](Moderato.Modules.Platform.md)), for the app's Migrator: schema `platform`, the module's outbox (it carries the audit records), history `platform.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Platform.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddPlatform()` in the Migrator's `DatabaseMigrations.Configure`, after the app's modules.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddPlatform();   // ConnectionStrings:Platform, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddPlatform(connectionStringName = "Platform")`|The platform migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`PlatformMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations · `platform`|
|`M_20261225_0001_CreatePlatform`|Version 1 (`2026_12_25_0001`); public only because FluentMigrator finds exported migrations|

## Rules
- A changed layout ships as a new migration in this package.
