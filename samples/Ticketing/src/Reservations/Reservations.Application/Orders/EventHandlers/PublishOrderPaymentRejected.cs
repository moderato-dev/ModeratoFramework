using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>Domain event → <see cref="OrderPaymentRejectedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishOrderPaymentRejected : IDomainEventHandler<OrderPaymentRejected>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(OrderPaymentRejected domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new OrderPaymentRejectedIntegrationEvent(domainEvent.OrderId, domainEvent.PaymentId, domainEvent.AmountInCents,
            OrderConstants.Currency, domainEvent.Reason, domainEvent.RejectedAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
