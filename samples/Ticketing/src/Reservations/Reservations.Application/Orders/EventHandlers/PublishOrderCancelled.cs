using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>Domain event → <see cref="OrderCancelledIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishOrderCancelled : IDomainEventHandler<OrderCancelled>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(OrderCancelled domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new OrderCancelledIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.Reason, domainEvent.PaymentId,
            domainEvent.RefundInCents, OrderConstants.Currency, domainEvent.CancelledAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
