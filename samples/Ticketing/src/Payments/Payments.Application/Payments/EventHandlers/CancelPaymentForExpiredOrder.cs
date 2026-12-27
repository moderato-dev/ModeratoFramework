using Moderato.Messaging.Abstractions;
using Payments.Domain.Shared.Payments;
using Reservations.Application.Contracts.Orders.Events;

namespace Payments.Application.Payments.EventHandlers;

public sealed class CancelPaymentForExpiredOrder(
    PendingPaymentCancellation cancellation
) : IIntegrationEventHandler<OrderExpiredIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        OrderExpiredIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return cancellation.CancelAsync(new OrderId(integrationEvent.OrderId.Value), cancellationToken);
    }
}
