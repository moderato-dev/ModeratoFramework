using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Moderato.Messaging.Abstractions;

namespace Reservations.Application.Orders.PlaceOrder;

/// <summary>Domain event → <see cref="OrderPlacedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishOrderPlaced : IDomainEventHandler<OrderPlaced>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(OrderPlaced domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new OrderPlacedIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.ExpiresAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
