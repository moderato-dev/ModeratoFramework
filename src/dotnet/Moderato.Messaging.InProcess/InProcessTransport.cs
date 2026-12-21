using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Moderato.Messaging.InProcess;

/// <summary>
/// Delivers each message straight to every subscription of its type through <see cref="IMessagePump"/>, in this
/// process. Messages with the same partition key go in batch order; other keys run concurrently. A subscriber that
/// throws fails the message (transient: the relay retries with backoff and the inbox skips subscribers that already
/// handled it); a rejection fails it permanently (dead letter).
/// </summary>
internal sealed partial class InProcessTransport(
    IMessagePump pump,
    IMessagingRegistry registry,
    ILogger<InProcessTransport> logger
) : IMessageTransport
{
    // Delivery count per message while it is being retried; this process only (a restart starts at 1 again).
    private readonly ConcurrentDictionary<Guid, int> _deliveries = new();

    public async Task<IReadOnlyList<SendFailure>> SendAsync(
        IReadOnlyList<MessageEnvelope> batch,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);

        var failures = new SendFailure?[batch.Count];
        var partitions = Enumerable.Range(0, batch.Count)
            .GroupBy(index => batch[index].PartitionKey ?? $"\0{index}", StringComparer.Ordinal)
            .Select(partition => DeliverInOrderAsync(batch, [.. partition], failures, cancellationToken));
        await Task.WhenAll(partitions).ConfigureAwait(false);
        return [.. failures.OfType<SendFailure>()];
    }

    private async Task DeliverInOrderAsync(
        IReadOnlyList<MessageEnvelope> batch,
        int[] indexes,
        SendFailure?[] failures,
        CancellationToken cancellationToken)
    {
        foreach (var index in indexes)
        {
            failures[index] = await DeliverAsync(batch[index], cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<SendFailure?> DeliverAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        var deliveryCount = _deliveries.AddOrUpdate(envelope.MessageId, 1, (_, count) => count + 1);
        string? transient = null;
        string? permanent = null;
        foreach (var subscription in registry.SubscriptionsFor(envelope.Type))
        {
            try
            {
                var result = await pump.DeliverAsync(
                    subscription.Name,
                    envelope,
                    deliveryCount,
                    cancellationToken).ConfigureAwait(false);
                if (result.Status is DeliveryStatus.Rejected or DeliveryStatus.NoHandler)
                {
                    permanent ??= $"{subscription.Name}: {result.Reason}";
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException
                || !cancellationToken.IsCancellationRequested)
            {
                LogSubscriberFailed(exception, envelope.MessageId, subscription.Name);
                transient ??= $"{subscription.Name}: {exception.GetType().Name}: {exception.Message}";
            }
        }

        if (transient is not null)
        {
            return new SendFailure(envelope.MessageId, transient);
        }

        _deliveries.TryRemove(envelope.MessageId, out _);
        return permanent is null ? null : new SendFailure(envelope.MessageId, permanent, IsPermanent: true);
    }

    [LoggerMessage(
        1,
        LogLevel.Warning,
        "Subscription {Subscription} failed message {MessageId}; it is redelivered with backoff")]
    private partial void LogSubscriberFailed(Exception exception, Guid messageId, string subscription);
}
