using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

/// <summary>
/// Domain event → <see cref="PaymentRefundedIntegrationEvent"/> in the outbox (partition: the order).
/// </summary>
public sealed class PublishPaymentRefunded : IDomainEventHandler<PaymentRefunded>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PaymentRefunded domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new PaymentRefundedIntegrationEvent(
                domainEvent.OrderId,
                domainEvent.PaymentId,
                domainEvent.AmountInCents,
                domainEvent.Currency,
                domainEvent.RefundedAt),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
