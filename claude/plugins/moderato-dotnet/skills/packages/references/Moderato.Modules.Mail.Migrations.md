# Moderato.Modules.Mail.Migrations

The migrations of the mail module: its outbox and inbox, and the table of failed mails, in schema `mail` (own history `mail.VersionInfo`).

## Install
1. `<PackageReference Include="Moderato.Modules.Mail.Migrations" />` in the app's Migrator.
2. `.AddMail()` (connection string `Mail`, or pass a name).

## Use
|API|Meaning|
|-|-|
|`MigratorBuilder.AddMail(name?)`|Adds the module's migrations|
|`MailMigrations.MigrateUp(connectionString)`|Applies them|

## Rules
- A migration is frozen; a later layout is a new migration.
- [Moderato.Modules.Mail](Moderato.Modules.Mail.md)
