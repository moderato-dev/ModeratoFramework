using System.Globalization;
using Azure.Messaging.ServiceBus;
using Moderato.Context;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.AzureServiceBus;

// The $DeadLetterQueue of every subscription; ID = <topic>/<subscription>/<sequence number>. Replay resends the message
// with its session and properties (tenant included) under a new broker MessageId (the topic's duplicate detection would
// drop the old one); the envelope ID travels in OriginalIdProperty, so inboxes still drop duplicates.
internal sealed class ServiceBusDeadLetters(
    ServiceBusConnection connection,
    ServiceBusTopology topology
) : IDeadLetters
{
    private const int ReceiveBatch = 100;
    private const int MaxReceiveRounds = 50;
    private static readonly TimeSpan ReceiveWait = TimeSpan.FromSeconds(2);

    public async Task<IReadOnlyList<DeadLetterEntry>> ListAsync(int take, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        var entries = new List<DeadLetterEntry>();
        foreach (var subscription in topology.Subscriptions)
        {
            await using var receiver = Receiver(subscription.Topic, subscription.Name);
            var messages = await receiver.PeekMessagesAsync(take, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            entries.AddRange(
                messages.Select(
                    m => new DeadLetterEntry(
                        Id(subscription.Topic, subscription.Name, m.SequenceNumber),
                        m.Subject ?? string.Empty,
                        m.EnqueuedTime,
                        Error(m),
                        m.DeliveryCount,
                        m.ApplicationProperties.GetValueOrDefault(ServiceBusEnvelopes.SourceProperty) as string
                            ?? string.Empty,
                        m.ApplicationProperties.GetValueOrDefault(ContextHeaders.TenantId) as string)));
        }

        return [.. entries.OrderBy(e => e.At).Take(take)];
    }

    public async Task<DeadLetterContent?> GetContentAsync(string id, CancellationToken cancellationToken)
    {
        if (!TryParse(id, out var topic, out var subscription, out var sequence))
        {
            return null;
        }

        await using var receiver = Receiver(topic, subscription);
        var message = await receiver.PeekMessageAsync(sequence, cancellationToken).ConfigureAwait(false);
        return message is { } found && found.SequenceNumber == sequence
            ? new DeadLetterContent(id, found.Body.ToString())
            : null;
    }

    public async Task<bool> ReplayAsync(string id, CancellationToken cancellationToken)
    {
        if (!TryParse(id, out var topic, out var subscription, out var sequence))
        {
            return false;
        }

        await using var receiver = Receiver(topic, subscription);
        if (await ReceiveAsync(receiver, sequence, cancellationToken).ConfigureAwait(false) is not { } message)
        {
            return false;
        }

        try
        {
            await using var sender = connection.Client.CreateSender(topic);
            await sender.SendMessageAsync(Resend(message), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await receiver.AbandonMessageAsync(message, cancellationToken: CancellationToken.None)
                .ConfigureAwait(false);
            throw;
        }

        await receiver.CompleteMessageAsync(message, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> DiscardAsync(string id, CancellationToken cancellationToken)
    {
        if (!TryParse(id, out var topic, out var subscription, out var sequence))
        {
            return false;
        }

        await using var receiver = Receiver(topic, subscription);
        if (await ReceiveAsync(receiver, sequence, cancellationToken).ConfigureAwait(false) is not { } message)
        {
            return false;
        }

        await receiver.CompleteMessageAsync(message, cancellationToken).ConfigureAwait(false);
        return true;
    }

    internal static ServiceBusMessage Resend(ServiceBusReceivedMessage message)
    {
        var resend = new ServiceBusMessage(message) { MessageId = Guid.NewGuid().ToString() };
        resend.ApplicationProperties.Remove("DeadLetterReason");
        resend.ApplicationProperties.Remove("DeadLetterErrorDescription");
        resend.ApplicationProperties[ServiceBusEnvelopes.OriginalIdProperty] =
            message.ApplicationProperties.GetValueOrDefault(ServiceBusEnvelopes.OriginalIdProperty)
            ?? message.MessageId;
        return resend;
    }

    // A dead letter queue has no lookup by sequence number: lock the messages until the wanted one is found or the
    // queue is empty (a released message would come back first in the next round), then release the others.
    internal static async Task<ServiceBusReceivedMessage?> ReceiveAsync(
        ServiceBusReceiver receiver,
        long sequence,
        CancellationToken cancellationToken)
    {
        var others = new List<ServiceBusReceivedMessage>();
        try
        {
            for (var round = 0; round < MaxReceiveRounds; round++)
            {
                var batch = await receiver.ReceiveMessagesAsync(ReceiveBatch, ReceiveWait, cancellationToken)
                    .ConfigureAwait(false);
                if (batch.Count == 0)
                {
                    return null;
                }

                ServiceBusReceivedMessage? found = null;
                foreach (var message in batch)
                {
                    if (message.SequenceNumber == sequence)
                    {
                        found = message;
                    }
                    else
                    {
                        others.Add(message);
                    }
                }

                if (found is not null)
                {
                    return found;
                }
            }

            return null;
        }
        finally
        {
            foreach (var message in others)
            {
                await receiver.AbandonMessageAsync(message, cancellationToken: CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
    }

    private ServiceBusReceiver Receiver(string topic, string subscription) =>
        connection.Client.CreateReceiver(
            topic,
            subscription,
            new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });

    private static string Id(string topic, string subscription, long sequence) =>
        string.Create(CultureInfo.InvariantCulture, $"{topic}/{subscription}/{sequence}");

    private bool TryParse(string id, out string topic, out string subscription, out long sequence)
    {
        topic = subscription = string.Empty;
        sequence = 0;
        var parts = id.Split('/');
        if (parts.Length != 3
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out sequence)
            || !topology.Subscriptions.Any(s => s.Topic == parts[0] && s.Name == parts[1]))
        {
            return false;
        }

        topic = parts[0];
        subscription = parts[1];
        return true;
    }

    private static string Error(ServiceBusReceivedMessage message) =>
        string.IsNullOrEmpty(message.DeadLetterErrorDescription)
            ? message.DeadLetterReason ?? string.Empty
            : $"{message.DeadLetterReason}: {message.DeadLetterErrorDescription}";
}
