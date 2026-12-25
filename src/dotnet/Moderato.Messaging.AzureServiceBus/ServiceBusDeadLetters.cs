using System.Globalization;
using Azure.Messaging.ServiceBus;
using Moderato.Context;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.AzureServiceBus;

// The dead letters of every subscription of the host's topology (the sub-queue $DeadLetterQueue). An ID is
// <topic>/<subscription>/<sequence number>. Replay resends the message to its topic with the same message ID, session
// and properties (the tenant included) and completes the dead letter; the consumers' inboxes drop what a subscription
// has already handled. Whoever holds the lock of the dead letter handles it: the other caller finds nothing.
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
            await sender.SendMessageAsync(new ServiceBusMessage(message), cancellationToken).ConfigureAwait(false);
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

    // A dead letter queue has no lookup by sequence number: lock messages until the wanted one is found, release the
    // others.
    private static async Task<ServiceBusReceivedMessage?> ReceiveAsync(
        ServiceBusReceiver receiver,
        long sequence,
        CancellationToken cancellationToken)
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
                    await receiver.AbandonMessageAsync(message, cancellationToken: CancellationToken.None)
                        .ConfigureAwait(false);
                }
            }

            if (found is not null)
            {
                return found;
            }
        }

        return null;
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
