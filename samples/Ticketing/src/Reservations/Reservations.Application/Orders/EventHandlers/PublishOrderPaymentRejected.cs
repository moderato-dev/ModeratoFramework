using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class PublishOrderPaymentRejected : IDomainEventHandler<OrderPaymentRejected>
{
    public ValueTask HandleAsync(OrderPaymentRejected domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(new OrderPaymentRejectedIntegrationEvent(
            domainEvent.OrderId,
            domainEvent.PaymentId,
            domainEvent.AmountInCents,
            OrderConstants.Currency,
            domainEvent.Reason,
            domainEvent.RejectedAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
