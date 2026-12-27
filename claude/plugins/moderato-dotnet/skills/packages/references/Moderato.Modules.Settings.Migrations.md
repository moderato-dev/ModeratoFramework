# Moderato.Modules.Settings.Migrations

The migrations of the settings module ([Moderato.Modules.Settings](Moderato.Modules.Settings.md)), for the app's Migrator: schema `settings`, the stored values, limits, locks and corrections, their revision, the encrypted secrets and the module's outbox, history `settings.VersionInfo`.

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
|`migrator.CorrectSettings(name, key, limit, correction)`|Data migration after a limit got tighter in code, once per name: a host's job corrects the values that do not fit|
|`SettingsMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations (tests) · `settings`|
|`M_20261224_0001_CreateSettingValues` · `M_20261224_0002_CreateSettingSecrets` · `M_20261224_0003_CreateSettingLimits` · `M_20261224_0004_CreateSettingCorrections`|Versions 1 to 4; public only because FluentMigrator finds exported migrations|

## Rules
- The schema matches the module's DbContext (`SchemaAssert` in the module's tests); a changed layout ships as a new migration in this package.
