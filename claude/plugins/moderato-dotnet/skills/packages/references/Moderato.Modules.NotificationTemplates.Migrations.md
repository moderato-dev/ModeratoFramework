# Moderato.Modules.NotificationTemplates.Migrations

The migrations of the [notification template module](Moderato.Modules.NotificationTemplates.md), for the app's Migrator: schema `notificationTemplates`, the versions of the texts and the module's outbox, history `notificationTemplates.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.NotificationTemplates.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddNotificationTemplates()` in the Migrator's `DatabaseMigrations.Configure`.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddNotificationTemplates();   // ConnectionStrings:NotificationTemplates, else Default
```
|Type|Meaning|
|-|-|
|`migrator.AddNotificationTemplates(connectionStringName = "NotificationTemplates")`|The migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`NotificationTemplatesMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations (tests) · `notificationTemplates`|
|`M_20261226_0001_CreateNotificationTemplates`|Version 1; public only because FluentMigrator finds exported migrations|

## Rules
- A changed layout ships as a new migration in this package.
