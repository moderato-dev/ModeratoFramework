# Moderato.Modules.MailTemplates.Migrations

The migrations of the [mail template module](Moderato.Modules.MailTemplates.md), for the app's Migrator: schema `mailTemplates`, the versions of the texts and the module's outbox, history `mailTemplates.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.MailTemplates.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddMailTemplates()` in the Migrator's `DatabaseMigrations.Configure`.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddMailTemplates();   // ConnectionStrings:MailTemplates, else Default
```
|Type|Meaning|
|-|-|
|`migrator.AddMailTemplates(connectionStringName = "MailTemplates")`|The migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`MailTemplatesMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations (tests) · `mailTemplates`|
|`M_20261225_0002_CreateMailTemplates`|Version 1; public only because FluentMigrator finds exported migrations|

## Rules
- A changed layout ships as a new migration in this package.
