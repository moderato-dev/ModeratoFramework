# Moderato.Notifications.Mail

The mail channel of notifications (ADR-0071), on top of the mail module (ADR-0070): one notification = one mail, and the summary mails.

## Install
1. `<PackageReference Include="Moderato.Notifications.Mail" />`
2. `services.AddModeratoNotificationMail(o => o.Module = "notifications")`: the module whose outbox queues the mails (its keyed `IMail`, `UseMail<TModule>()`); required, no default.
3. Register `INotificationMailAddresses` (the app's user data: user ID to `MailRecipient`; `null` = no mail).
4. The mail module (`AddModeratoMail`, a transport, `IMailVault`) and `AddModeratoNotifications` are there.

## Use
|Type|What|
|-|-|
|`MailChannel`|Channel `mail` and `INotificationDigestSender`: queues `NotificationMail` (optional type, with the type as unsubscribe topic; the summary mail in the tenant of the digest) or `RequiredNotificationMail` (required type: no unsubscribe button), in the language of the delivery|
|`NotificationMail`, `RequiredNotificationMail`, `NotificationDigestMail`|The three mail types, registered by the package (kind notification). Text + HTML, HTML-encoded, with the link to the detail screen `/notifications/<id>`; actions are named, confirmed in the app|
|`NotificationMailUnsubscribe`|The `IMailUnsubscribeHandler`: the one-click POST reads the type from the mail (`MailUnsubscription.Topic`) and switches off that type, or all optional types when `MailOptions.UnsubscribeScope` or the type's `Unsubscribe` says `AllOptional`; a summary mail names no type, so it switches off all optional types; required types stay on|

## Rules
- Summary choices (daily, weekly) never reach the channel: the dispatcher parks them in the digest store; `NotificationDigestRunner` sends one `NotificationDigestMail` per user.
- Admins edit the texts with the mail module editor (#359); the layout of the master template applies when the app swaps the types for Markdown mails.
- [Notifications](../../dotnet-backend/references/notifications.md) · [Mail](Moderato.Mail.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
