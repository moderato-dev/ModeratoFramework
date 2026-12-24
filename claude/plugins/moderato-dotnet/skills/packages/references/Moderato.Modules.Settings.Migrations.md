# Moderato.Modules.Settings.Migrations

The migrations of the settings module ([Moderato.Modules.Settings](Moderato.Modules.Settings.md)), for the app's Migrator: schema `settings`, the stored values, their revision, the encrypted secrets and the module's outbox, history `settings.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Settings.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddSettings()` in the Migrator's `DatabaseMigrations.Configure`.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddSettings();   // ConnectionStrings:Settings, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddSettings(connectionStringName = "Settings")`|The settings migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`SettingsMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations (tests) · `settings`|
|`CreateSettingValues` · `CreateSettingSecrets`|Versions 1 and 2; public only because FluentMigrator finds exported migrations|

## Rules
- The schema matches the module's DbContext (`SchemaAssert` in the module's tests); a changed layout ships as a new migration in this package.
