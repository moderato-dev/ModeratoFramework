using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Moderato.Messaging.Abstractions;

namespace Payments.Application.Payments.RecordNotification;

/// <summary>Domain event → <see cref="PaymentSucceededIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishPaymentSucceeded : IDomainEventHandler<PaymentSucceeded>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PaymentSucceeded domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new PaymentSucceededIntegrationEvent(domainEvent.OrderId, domainEvent.PaymentId, domainEvent.AmountInCents, domainEvent.Currency, domainEvent.SucceededAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
