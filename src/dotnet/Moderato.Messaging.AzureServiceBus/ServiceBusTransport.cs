using System.Collections.Concurrent;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// Sends each message to the topic of its module (one sender per topic, reused), in
/// <see cref="ServiceBusMessageBatch"/>es that respect the broker's size limit. Topics run concurrently; within a
/// topic, batches go in order and a failed batch holds back the rest of that topic (no later message of a key
/// overtakes). Too large ⇒ permanent failure; everything else ⇒ transient (the relay backs off).
/// </summary>
internal sealed partial class ServiceBusTransport(
    ServiceBusClient client,
    ILogger logger
) : IMessageTransport,
    IAsyncDisposable
{
    /// <summary>A cap on messages per batch besides the size limit (the service rejects very large counts).</summary>
    internal const int MaxMessagesPerBatch = 100;

    private readonly ConcurrentDictionary<string, Lazy<ServiceBusSender>> _senders = new(StringComparer.Ordinal);

    public async Task<IReadOnlyList<SendFailure>> SendAsync(
        IReadOnlyList<MessageEnvelope> batch,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);

        var failures = new ConcurrentQueue<SendFailure>();
        var topics = batch.GroupBy(envelope => ServiceBusTopology.TopicFor(envelope.Type), StringComparer.Ordinal);
        await Task.WhenAll(
            topics.Select(
                topic => SendToTopicAsync(topic.Key, [.. topic], failures, cancellationToken))).ConfigureAwait(
                false);
        if (failures.IsEmpty)
        {
            return [];
        }

        var order = new Dictionary<Guid, int>(batch.Count);
        for (var index = 0; index < batch.Count; index++)
        {
            order.TryAdd(batch[index].MessageId, index);
        }

        return [.. failures.OrderBy(failure => order.GetValueOrDefault(failure.MessageId))];
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var sender in _senders.Values.Where(sender => sender.IsValueCreated))
        {
            await sender.Value.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task SendToTopicAsync(
        string topic,
        MessageEnvelope[] envelopes,
        ConcurrentQueue<SendFailure> failures,
        CancellationToken cancellationToken)
    {
        var next = 0;
        var pending = new List<MessageEnvelope>();
        try
        {
            var sender = _senders.GetOrAdd(
                topic,
                name => new Lazy<ServiceBusSender>(() => client.CreateSender(name))).Value;
            while (next < envelopes.Length)
            {
                using var batch = await sender.CreateMessageBatchAsync(cancellationToken).ConfigureAwait(false);
                pending.Clear();
                while (next < envelopes.Length && pending.Count < MaxMessagesPerBatch)
                {
                    var envelope = envelopes[next];
                    if (batch.TryAddMessage(ServiceBusEnvelopes.ToMessage(envelope)))
                    {
                        pending.Add(envelope);
                    }
                    else if (pending.Count == 0)
                    {
                        LogTooLarge(envelope.MessageId, envelope.Type, topic, batch.MaxSizeInBytes);
                        failures.Enqueue(new SendFailure(
                            envelope.MessageId,
                            $"The message is too large for topic {topic} (more than {batch.MaxSizeInBytes} bytes in a "
                            + "batch).",
                            IsPermanent: true));
                    }
                    else
                    {
                        break;
                    }

                    next++;
                }

                if (pending.Count > 0)
                {
                    await sender.SendMessagesAsync(batch, cancellationToken).ConfigureAwait(false);
                    pending.Clear();
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException
            || !cancellationToken.IsCancellationRequested)
        {
            var heldBack = envelopes.Length - next;
            LogBatchFailed(exception, pending.Count, topic, heldBack);
            var error = Describe(exception);
            var isPermanent = pending.Count == 1
                && exception is ServiceBusException { Reason: ServiceBusFailureReason.MessageSizeExceeded };
            foreach (var envelope in pending)
            {
                failures.Enqueue(new SendFailure(envelope.MessageId, error, isPermanent));
            }

            foreach (var envelope in envelopes.Skip(next))
            {
                failures.Enqueue(
                    new SendFailure(
                        envelope.MessageId,
                        $"Held back: an earlier batch to topic {topic} failed ({error})"));
            }
        }
    }

    private static string Describe(Exception exception) => exception is ServiceBusException serviceBus
        ? $"{nameof(ServiceBusException)} {serviceBus.Reason}: {serviceBus.Message}"
        : $"{exception.GetType().Name}: {exception.Message}";

    [LoggerMessage(
        1,
        LogLevel.Error,
        "Message {MessageId} ({MessageType}) is too large for topic {Topic} (max {MaxSizeInBytes} bytes); it is "
        + "dead-lettered in the outbox")]
    private partial void LogTooLarge(Guid messageId, string messageType, string topic, long maxSizeInBytes);

    [LoggerMessage(
        2,
        LogLevel.Warning,
        "Sending {Count} messages to topic {Topic} failed, {HeldBack} more held back; the relay retries them with "
        + "backoff")]
    private partial void LogBatchFailed(Exception exception, int count, string topic, int heldBack);
}
