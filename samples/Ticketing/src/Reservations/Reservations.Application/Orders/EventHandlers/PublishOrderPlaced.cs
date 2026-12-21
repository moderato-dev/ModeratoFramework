using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>Domain event → <see cref="OrderPlacedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishOrderPlaced : IDomainEventHandler<OrderPlaced>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(OrderPlaced domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new OrderPlacedIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.ExpiresAt),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
