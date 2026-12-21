using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>Domain event → <see cref="OrderCheckoutRequestedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishOrderCheckoutRequested : IDomainEventHandler<OrderCheckoutRequested>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(OrderCheckoutRequested domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new OrderCheckoutRequestedIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.AmountInCents,
            domainEvent.Currency, domainEvent.Buyer.Email, domainEvent.Buyer.Name, domainEvent.ExpiresAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
