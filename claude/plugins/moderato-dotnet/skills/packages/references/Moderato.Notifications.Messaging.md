# Moderato.Notifications.Messaging

Lets a module queue notifications through its outbox, in the transaction of the business change (ADR-0071, ADR-0019). After the commit the handler dispatches them to the channels.

## Install
1. `<PackageReference Include="Moderato.Notifications.Messaging" />` in the module.
2. In the module's `AddMessaging`: `m.UseNotifications<MyModule>()`.
3. Inject `[FromKeyedServices("<module>")] INotifications notifications`: `notifications.To(userId).Send(new TicketAssigned(t)).Queue()`.
4. The module that dispatches (with `AddModeratoNotifications()`) subscribes the handler per queueing module: `SubscribesAs<NotificationQueuedIntegrationEvent, DispatchQueuedNotification>(NotificationQueuedIntegrationEvent.MessageTypeOf("<module>"))`.

## Use
|API|Meaning|
|-|-|
|`m.UseNotifications<TModule>()`|Publishes `<module>.notification-queued.v1`, adds the keyed `INotifications` (tenant of the scope; outbox partition = user)|
|`NotificationQueuedIntegrationEvent`|The wire event: the queued notification as JSON|
|`DispatchQueuedNotification`|Handler: reads the event, calls `NotificationDispatcher`, which also commits what a channel staged (the mail)|

## Rules
- [Notifications](../../dotnet-backend/references/notifications.md) · [Moderato.Notifications](Moderato.Notifications.md)
