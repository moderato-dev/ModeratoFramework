using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>Domain event → <see cref="OrderExpiredIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishOrderExpired : IDomainEventHandler<OrderExpired>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(OrderExpired domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new OrderExpiredIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.ExpiredAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
