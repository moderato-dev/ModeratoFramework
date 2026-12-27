# Notifications (ADR-0071)

One type per notification, in code; queued through the module's outbox like mail. Opt-in packages: [Notifications.Abstractions](../../packages/references/Moderato.Notifications.Abstractions.md) (Application), [Notifications](../../packages/references/Moderato.Notifications.md) (host); channels are their own packages.

## Flow
|Step|Who|What|
|-|-|-|
|1. Queue|Your handler|`notifications.To(userId).Send(new TicketAssigned(..)).Queue()`|
|2. Route|`NotificationRouter`|Type default, then tenant/app policy, then the user's choice|
|3. Send|`NotificationDispatcher`|Per channel in the language of the recipient; mail by summary waits in the digest store|
|4. Summary|`NotificationDigestRunner`|Hourly: one mail per user, unread items only|

## Rules
- Only users of the app. Outside the app: a transactional mail.
- Texts are translation keys + parameters, never finished strings. Actions are on the type, never per send.
- Required (`IsRequired`): cannot be switched off, mail at once, no unsubscribe button.
- A mail carries the RFC 8058 one-click unsubscribe; the client app chooses via `Unsubscribe`: this type, or all optional mails.
- Actions from mail or push open the notification in the app; the app names what each does and the page of each item: [shell](../../../../moderato-react/skills/react-frontend/references/shell.md) (`NotificationTargets`). Only an action with `CanRunDirectly` has a direct link (one user, one action, limited in time; permission checked at the click).
- Admins change texts on a screen: opt-in [Modules.NotificationTemplates](../../packages/references/Moderato.Modules.NotificationTemplates.md), a text per channel (app, mail, push) and language; the app chooses per type who may (nobody, platform, tenant, both). Separate from the mail texts. Text in code stays the original; fields are the plain values of the type record.
- Summary choices per type: `MailChoices`; one choice = the user cannot pick.
- Push types say `LockScreen`: no default; a type that did not say shows the neutral text.
- Channels are their own packages the app chooses: [Notifications.Mail](../../packages/references/Moderato.Notifications.Mail.md), [Notifications.Push](../../packages/references/Moderato.Notifications.Push.md) (devices, payload, tap opens `/notifications/<id>`); an app writes its own with `INotificationChannel`.
- Inbox ([Notifications.Inbox](../../packages/references/Moderato.Notifications.Inbox.md), endpoints [Notifications.AspNetCore](../../packages/references/Moderato.Notifications.AspNetCore.md)): the app sets `PollInterval` and `Retention` (required); read on one device = read everywhere, with time and device; archived or read items are skipped by summaries.
- Links in mail and push carry the tenant of the notification; never build them from `/notifications/<id>` yourself (`ITenantLinks`).
- Everything works without tenants; with tenants only the open tenant counts (#360 for more).
