namespace Moderato.Messaging;

/// <summary>
/// Outbound port: sends relayed outbox messages to their subscribers. Exactly one adapter per host
/// (<c>m.UseInProcess()</c>, <c>m.UseAzureServiceBus(...)</c>). Application code never uses it.
/// </summary>
public interface IMessageTransport
{
    /// <summary>Sends a batch; messages with the same <see cref="MessageEnvelope.PartitionKey"/> go in batch order.
    /// Every message not returned counts as sent. Throws when the whole batch failed: the relay retries every message
    /// with backoff.</summary>
    /// <returns>The failures; empty when all were sent.</returns>
    Task<IReadOnlyList<SendFailure>> SendAsync(
        IReadOnlyList<MessageEnvelope> batch,
        CancellationToken cancellationToken);
}
