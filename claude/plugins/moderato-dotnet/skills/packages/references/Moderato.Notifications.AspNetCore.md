# Moderato.Notifications.AspNetCore

The inbox endpoints and the web push subscription endpoints of the signed-in user in the open tenant (ADR-0071); the bell and `<PushToggle />` of `@moderato-dev/shell` call them.

## Install
1. `<PackageReference Include="Moderato.Notifications.AspNetCore" />` in the Api layer.
2. `services.AddModeratoNotificationInboxApi()` (problem details and the texts of the errors) next to `AddModeratoNotificationInbox`.
3. `app.MapNotificationInbox()` (default `/api/notifications`; returns the group for more conventions).

## Use
|Endpoint|Meaning|
|-|-|
|`GET /state`|`{ unreadCount, pollIntervalSeconds }`: the bell|
|`GET /{id}`|One item (also archived): the detail screen; 404 when it is not the user's in the open tenant|
|`GET /?archived&skip&take`|`{ items, hasMore }`, newest first (`take` at most 100)|
|`POST /{id}/read`, `POST /read-all`|Body `{ device }`; `read-all` answers the number of items changed|
|`POST /{id}/archive`|204; an unknown item: 404 `notifications.not-found`|

## Web push (PWA)
`app.MapNotificationPush()` (default `/api/notifications/push`; needs `AddModeratoWebPush`, `AddModeratoNotificationPush` and an `IPushDeviceStore`):
|Endpoint|Meaning|
|-|-|
|`GET /key`|`{ publicKey }`: the VAPID key the browser subscribes with|
|`PUT /devices`|Body `{ endpoint, p256dh, auth }` (a browser `PushSubscription`): saves the device of the user; the same endpoint twice = one device. A non-HTTPS endpoint or empty keys: 400|

## Rules
- Requires authorization; the user is `FindUserId()`, the tenant `ITenantContext` (none without tenants).
- [Moderato.Notifications.Inbox](Moderato.Notifications.Inbox.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
