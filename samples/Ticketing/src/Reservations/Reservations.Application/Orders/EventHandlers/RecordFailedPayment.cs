using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class RecordFailedPayment(
    CancelOrderAfterFailedPayment cancelOrder
) : IIntegrationEventHandler<PaymentFailedIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        PaymentFailedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return cancelOrder.HandleAsync(
            new FailedPayment(
                new OrderId(integrationEvent.OrderId.Value),
                integrationEvent.PaymentId.Value,
                integrationEvent.Reason),
            cancellationToken);
    }
}
