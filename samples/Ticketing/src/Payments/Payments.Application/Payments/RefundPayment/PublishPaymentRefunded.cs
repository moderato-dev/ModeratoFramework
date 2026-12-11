using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Moderato.Messaging.Abstractions;

namespace Payments.Application.Payments.RefundPayment;

/// <summary>Domain event → <see cref="PaymentRefundedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishPaymentRefunded : IDomainEventHandler<PaymentRefunded>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PaymentRefunded domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new PaymentRefundedIntegrationEvent(domainEvent.OrderId, domainEvent.PaymentId, domainEvent.AmountInCents, domainEvent.Currency, domainEvent.RefundedAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
