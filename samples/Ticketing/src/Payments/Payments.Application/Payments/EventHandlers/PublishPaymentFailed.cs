using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

public sealed class PublishPaymentFailed : IDomainEventHandler<PaymentFailed>
{
    public ValueTask HandleAsync(PaymentFailed domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new PaymentFailedIntegrationEvent(
                domainEvent.OrderId,
                domainEvent.PaymentId,
                domainEvent.Reason,
                domainEvent.FailedAt),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
