# Moderato.Modules.Files.Migrations

The migrations of [Moderato.Modules.Files](Moderato.Modules.Files.md), for the app's Migrator: schema `files`, the file records and the module's inbox/outbox, history `files.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Files.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddFiles()` in the Migrator's `DatabaseMigrations.Configure`, after the app's modules.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddFiles();   // ConnectionStrings:Files, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddFiles(connectionStringName = "Files")`|The files migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`FilesMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations · `files`|
|`M_20261224_0001_CreateFiles`|Version 1; public only because FluentMigrator finds exported migrations|

## Rules
- The schema matches the module's DbContext (tested with `SchemaAssert`); a changed layout ships as a new migration in this package.
