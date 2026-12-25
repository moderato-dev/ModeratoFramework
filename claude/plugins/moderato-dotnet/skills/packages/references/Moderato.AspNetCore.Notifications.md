# Moderato.AspNetCore.Notifications

The inbox endpoints of the signed-in user in the open tenant (ADR-0071); the bell of `@moderato-dev/shell` calls them.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Notifications" />` in the Api layer.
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

## Rules
- Requires authorization; the user is `FindUserId()`, the tenant `ITenantContext` (none without tenants).
- [Moderato.Notifications.Inbox](Moderato.Notifications.Inbox.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
