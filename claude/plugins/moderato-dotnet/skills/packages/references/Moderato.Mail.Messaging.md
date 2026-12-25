# Moderato.Mail.Messaging

Lets a module queue mail through its outbox, in the transaction of the business change (ADR-0070, ADR-0019). The mail is stored encrypted with ASP.NET Core Data Protection, recipient included.

## Install
1. `<PackageReference Include="Moderato.Mail.Messaging" />` in the module.
2. In the module's `AddMessaging`: `m.UseMail<MyModule>()`. The mail module lists the module in `UsedBy`.
3. Inject `[FromKeyedServices("<module>")] IMail mail`.
4. The host shares the Data Protection keys between all instances; without them waiting mails cannot be read.

## Use
|API|Meaning|
|-|-|
|`m.UseMail<TModule>()`|Publishes `<module>.mail-queued.v1`, adds the keyed `IMail`; `TModule` tells the event type of modules apart|
|`MailQueuedIntegrationEvent`|The wire event: only the encrypted payload|

A transactional mail adds an audit record `audit.mail.queued` (template, recipient; no content) in the same unit of work, when the module audits. A notification does not.

## Rules
- The outbox row holds nothing readable: not the recipient, not the model, not the mail type.
- [Mail](../../dotnet-backend/references/mail.md)
