using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

public sealed class PublishRefundRequested : IDomainEventHandler<RefundRequested>
{
    public ValueTask HandleAsync(RefundRequested domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new RefundRequestedIntegrationEvent(domainEvent.PaymentId, domainEvent.OrderId, domainEvent.Reason),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
