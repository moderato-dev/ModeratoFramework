using System.Text.Json;
using Moderato.Messaging.Abstractions;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Messaging;

/// <summary>Dispatches a queued notification to its channels. The notifications module subscribes it to the
/// <c>notification-queued</c> event of every module in <c>UsedBy</c>:
/// <c>SubscribesAs&lt;NotificationQueuedIntegrationEvent, DispatchQueuedNotification&gt;(...)</c>.</summary>
/// <param name="dispatcher">The dispatcher.</param>
public sealed class DispatchQueuedNotification(
    NotificationDispatcher dispatcher
) : IIntegrationEventHandler<NotificationQueuedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        NotificationQueuedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var notification = JsonSerializer.Deserialize<QueuedNotification>(integrationEvent.Payload)
            ?? throw new InvalidOperationException("The queued notification is empty.");
        await dispatcher.DispatchAsync(notification, cancellationToken).ConfigureAwait(false);
        return MessageOutcome.Handled;
    }
}
