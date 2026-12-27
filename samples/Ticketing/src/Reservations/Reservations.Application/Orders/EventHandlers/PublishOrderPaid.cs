using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class PublishOrderPaid : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(new OrderPaidIntegrationEvent(
            domainEvent.OrderId,
            domainEvent.PerformanceId,
            domainEvent.PaymentId,
            domainEvent.AmountInCents,
            domainEvent.Currency,
            domainEvent.Seats,
            domainEvent.PaidAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
