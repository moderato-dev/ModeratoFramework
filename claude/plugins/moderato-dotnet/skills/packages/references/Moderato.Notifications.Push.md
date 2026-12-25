# Moderato.Notifications.Push

The web push channel (PWA) of notifications (ADR-0071): sends to the devices of the user with [Moderato.WebPush](Moderato.WebPush.md).

## Install
1. `<PackageReference Include="Moderato.Notifications.Push" />`
2. `services.AddModeratoWebPush(o => …)` (VAPID keys, subject) and `services.AddModeratoNotificationPush()`.
3. Register an `IPushDeviceStore` (port in `Moderato.Notifications.Abstractions`; the app's persistence saves `PushDevice`: user, endpoint, two keys; `InMemoryPushDeviceStore` for development and tests). The browser hands over its `PushSubscription` once the user allowed push: `app.MapNotificationPush()` ([AspNetCore.Notifications](Moderato.AspNetCore.Notifications.md)) saves it with `AddAsync`; the shell's `<PushToggle />` and the template's `public/sw.js` are the browser side.

## Use
|Type|What|
|-|-|
|`PushChannel`|Channel `push`: one message per device of the user. A gone device (404/410) is removed; another failure is logged, the others still get it|
|`PushPayload`|The JSON the service worker gets: `id`, `typeKey`, `title`, `body`, `url`. `url` = `NotificationPaths.Detail(id)` (`/notifications/<id>`), with the tenant in front when the app names it in the path (`/t/acme/...`, `ITenantLinks`): the service worker opens it on a tap (shell: `notificationsFeature()`)|
|`IPushSender`|Sends one payload; default `WebPushClient`, urgency high. Replace it in tests|

## Rules
- The type's `LockScreen` decides: `Details` = title and body; `Neutral`, or a type that did not say = the text of key `notifications.push.neutral` ("You have a new message"), empty body.
- The payload is cut to fit one push message (3900 bytes).
- Device management in the UI is later (NO-16); Teams and Slack are #452.
- [Notifications](../../dotnet-backend/references/notifications.md) · [WebPush](Moderato.WebPush.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
