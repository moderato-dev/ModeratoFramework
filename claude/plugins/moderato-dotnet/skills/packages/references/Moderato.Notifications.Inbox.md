# Moderato.Notifications.Inbox

The app inbox as a notification channel (ADR-0071): stores what is sent, read state shared over devices that keeps when and where it was read, archive, retention. Summary mails skip what was read here.

## Install
1. `<PackageReference Include="Moderato.Notifications.Inbox" />`
2. `services.AddModeratoNotificationInbox(o => { o.PollInterval = …; o.Retention = …; })`: both are required, no default (the app does not start without them).
3. Register an `INotificationInboxStore` (the app's persistence; `InMemoryNotificationInboxStore` for development and tests).
4. A job runs `InboxRetention.RunAsync(now)`, for example daily.

## Use
|Type|What|
|-|-|
|`InboxChannel`|Channel `inbox`: stores a delivery; the same ID twice adds once (retried send)|
|`InboxService`|What a user does: `GetStateAsync` (unread count + poll interval), `GetAsync` (one item, the detail screen), `ListAsync` (inbox or archive, newest first), `MarkReadAsync`, `MarkAllReadAsync`, `ArchiveAsync`. Everything is per user and per tenant (`null` without tenants)|
|`INotificationInboxStore`|The port: the first read keeps its time and device; an item of someone else or another tenant is "not found"|
|`InboxRetention`|Deletes items older than `Retention`, read or not|
|`INotificationReadState`|Registered by the package: the digest runner skips items read or archived here|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`PollInterval`|none (required, 5 s or more)|How often the bell asks; sent to the browser in the state answer|
|`Retention`|none (required, 1 day or more)|How long an item is kept, from its creation|

## Rules
- Read on any device = read everywhere; a second device never changes the first time and device.
- Only the open tenant is shown (all tenants: #360). Tests run with and without tenants.
- Endpoints: [Moderato.Notifications.AspNetCore](Moderato.Notifications.AspNetCore.md); bell: `NotificationBell` of [shell](../../../../moderato-react/skills/react-frontend/references/shell.md).
- [Notifications](../../dotnet-backend/references/notifications.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
