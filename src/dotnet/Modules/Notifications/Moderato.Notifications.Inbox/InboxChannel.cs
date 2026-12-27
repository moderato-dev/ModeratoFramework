using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Inbox;

/// <summary>The inbox as a notification channel.</summary>
public sealed class InboxChannel(
    INotificationInboxStore store
) : INotificationChannel
{
    /// <inheritdoc />
    public string Key => NotificationChannels.Inbox;

    /// <inheritdoc />
    public string NameKey => "notifications.channels.inbox";

    /// <inheritdoc />
    public Task SendAsync(NotificationDelivery delivery, CancellationToken cancellationToken) =>
        store.AddAsync(
            new InboxItem(
                delivery.Id, delivery.UserId, delivery.TypeKey, delivery.Title, delivery.Body, delivery.CreatedAt)
            {
                TenantId = delivery.TenantId,
                About = delivery.About,
                Actions = delivery.Actions,
            },
            cancellationToken);
}
