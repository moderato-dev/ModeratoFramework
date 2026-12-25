# Moderato.Modules.Mail

The central mail module (ADR-0070): subscribes to the mails of the listed modules, sends each with the job `mail.send` (retries with backoff, throttling), keeps the mails that failed after all attempts for the admins and removes them after `FailedRetention` (job `mail.clean-up-failed`, 03:41 UTC). Schema `mail`.

## Install
1. `<PackageReference Include="Moderato.Modules.Mail" />` in the host, plus one provider package.
2. `builder.AddMailModule(mail => mail.UsedBy("identity", "events").UseSqlServerConnectionString("Mail", fallbackName: "Default"))`.
3. Each listed module: `m.UseMail<TModule>()` ([Moderato.Mail.Messaging](Moderato.Mail.Messaging.md)).
4. Migration: `.AddMail()` in the app's Migrator ([Moderato.Modules.Mail.Migrations](Moderato.Modules.Mail.Migrations.md)).
5. The host has messaging, jobs, shared Data Protection keys and `Moderato:Mail` settings ([Moderato.Mail](Moderato.Mail.md)).

## Use
|API|Meaning|
|-|-|
|`UsedBy(modules)`|The modules that queue mail, at least one|
|`UseSqlServerConnectionString(name, sqlServer?, fallbackName?)`|Its database|
|`GET /api/moderato/mail/failed`|Failed mails, paged (`PagedResult`): type, time, error; never the content or the recipient|
|`POST /api/moderato/mail/failed/{id}/send-again`|Sends with the current text; leaves the list|
|`DELETE /api/moderato/mail/failed/{id}`|Deletes it|
|`MailPermissions.ManageFailed`|`mail.failed.manage`: needed for the three endpoints. In a role of a tenant: its failed mails. In a role of the platform (`RoleLevels.App`), for a user without a tenant: those of no tenant, such as a mail to a platform admin. No list over all tenants|
|`IFailedMails` (namespace `Moderato.Modules.Mail.Application`)|The same, for code. A tenant sees its own failed mails, the host scope those of no tenant|

A failed mail stays encrypted in its row. Retries: the job runtime (`MaxAttempts` of the options).

## Rules
- A module never references this package, only the host does.
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
