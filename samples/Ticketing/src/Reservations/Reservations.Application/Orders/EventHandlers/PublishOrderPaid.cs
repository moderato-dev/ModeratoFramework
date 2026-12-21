using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders.Events;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>Domain event → <see cref="OrderPaidIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishOrderPaid : IDomainEventHandler<OrderPaid>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new OrderPaidIntegrationEvent(domainEvent.OrderId, domainEvent.PerformanceId, domainEvent.PaymentId, domainEvent.AmountInCents,
            domainEvent.Currency, domainEvent.Seats, domainEvent.PaidAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
