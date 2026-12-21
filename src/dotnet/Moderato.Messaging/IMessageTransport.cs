namespace Moderato.Messaging;

/// <summary>
/// Outbound port: sends relayed outbox messages to their subscribers. Exactly one adapter per host
/// (<c>m.UseInProcess()</c>, <c>m.UseAzureServiceBus(...)</c>). Application code never uses it.
/// </summary>
public interface IMessageTransport
{
    /// <summary>
    /// Sends a batch. Messages with the same <see cref="MessageEnvelope.PartitionKey"/> are sent in batch order.
    /// Returns the messages that were not sent; every other message is confirmed (the relay marks it sent).
    /// Throws when the whole batch failed (e.g. broker unreachable): the relay retries every message with backoff.
    /// </summary>
    /// <param name="batch">The messages, oldest first.</param>
    /// <param name="cancellationToken">Cancels the send; nothing is marked, leases expire.</param>
    /// <returns>The failures; empty when all were sent.</returns>
    Task<IReadOnlyList<SendFailure>> SendAsync(
        IReadOnlyList<MessageEnvelope> batch,
        CancellationToken cancellationToken);
}
