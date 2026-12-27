using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class PublishOrderCancelled : IDomainEventHandler<OrderCancelled>
{
    public ValueTask HandleAsync(OrderCancelled domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(new OrderCancelledIntegrationEvent(
            domainEvent.OrderId,
            domainEvent.PerformanceId,
            domainEvent.Reason,
            domainEvent.PaymentId,
            domainEvent.RefundInCents,
            OrderConstants.Currency,
            domainEvent.CancelledAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
