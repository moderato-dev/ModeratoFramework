namespace Moderato.Messaging;

/// <summary>
/// Inbound port, implemented by <c>Moderato.Messaging</c> and called by transport adapters for each received message
/// and subscription: new DI scope, context restored, inbox checked, event deserialised, handler called.
/// </summary>
public interface IMessagePump
{
    /// <summary>Delivers one message to one subscription. An exception means "not handled, retry later" (redeliver with
    /// backoff); <see cref="DeliveryStatus.Rejected"/> means "dead-letter now with
    /// <see cref="DeliveryResult.Reason"/>".</summary>
    /// <returns>What happened; it must not be ignored.</returns>
    Task<DeliveryResult> DeliverAsync(
        string subscription,
        MessageEnvelope envelope,
        int deliveryCount,
        CancellationToken cancellationToken);
}
