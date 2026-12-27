using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class PublishOrderExpired : IDomainEventHandler<OrderExpired>
{
    public ValueTask HandleAsync(OrderExpired domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new OrderExpiredIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.ExpiredAt),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
