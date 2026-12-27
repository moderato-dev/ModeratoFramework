using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

public sealed class PublishPaymentRefunded : IDomainEventHandler<PaymentRefunded>
{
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
