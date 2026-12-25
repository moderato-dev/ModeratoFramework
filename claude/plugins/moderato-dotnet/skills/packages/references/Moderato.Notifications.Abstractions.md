# Moderato.Notifications.Abstractions

What a module's Application sees of notifications (ADR-0071): a notification type in code, the fluent builder, texts as translation keys, actions, entity links and the channel port. No storage, no sending.

## Install
1. `<PackageReference Include="Moderato.Notifications.Abstractions" />`
2. Register the type with `services.AddNotificationType<T>()` ([Moderato.Notifications](Moderato.Notifications.md)).

## Use
```csharp
public sealed record TicketAssigned(string Ticket, string Id) : INotificationType<TicketAssigned>
{
    public static string Key => "tickets.assigned";                // <module>.<kebab-name>, never renamed
    public static string Description => "A ticket is assigned to you.";
    public static string RecipientRule => "the assignee";
    public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];
    public static IReadOnlyList<NotificationAction> Actions =>      // on the type, never per send
        [new("open", "tickets.open"), new("read", "tickets.mark-read", CanRunDirectly: true)];

    public NotificationText Title => NotificationText.Of("tickets.assigned.title", ("ticket", Ticket));
    public NotificationText Body => NotificationText.Of("tickets.assigned.body");
    NotificationEntityLink? INotificationType.About => new("ticket", Id);   // opens the detail
}

notifications.To(user.Id).Send(new TicketAssigned(ticket.Code, ticket.Id)).Queue();   // before SaveChanges
```
|API|Meaning|
|-|-|
|`INotificationType<TSelf>`|Record = the data of one notification. Static: `Key`, `Description`, `RecipientRule`, `Channels`, `DefaultChannels`, `IsRequired`, `Actions`, `MailChoices`, `DefaultMailFrequency`, `Unsubscribe`, `LockScreen`. Instance: `Title`, `Body`, `About`, `Compose(channel)` for a text per channel|
|`NotificationBuilder`|`Send(model)`, `About(type, id)`, `InLanguage(code)`, `Queue()`|
|`NotificationText`|Translation key + parameters; translated per recipient|
|`NotificationFrequency`|`Now`, `Daily`, `Weekly`, `Off`, `Schedule(hour, days)`|
|`INotificationChannel`|The port a channel package implements (inbox, mail, push); gets a `NotificationDelivery`, already translated. One that only stages (an outbox) stores it in `CommitAsync`, called once after all channels sent|
|`IPushDeviceStore`, `PushDevice`|The devices of a user that allowed web push; the app's persistence implements it ([Notifications.Push](Moderato.Notifications.Push.md))|

## Rules
- Only for users of the app: no user, no notification. Someone outside the app gets a mail through [Mail](Moderato.Mail.Abstractions.md).
- A type with the push channel must set `LockScreen` (`Details` or `Neutral`): no default.
- [Notifications](../../dotnet-backend/references/notifications.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
