using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class PublishOrderPlaced : IDomainEventHandler<OrderPlaced>
{
    public ValueTask HandleAsync(OrderPlaced domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new OrderPlacedIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.ExpiresAt),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
