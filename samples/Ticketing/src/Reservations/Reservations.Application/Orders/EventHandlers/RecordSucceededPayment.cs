using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class RecordSucceededPayment(
    MarkOrderPaid markOrderPaid
) : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        PaymentSucceededIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return markOrderPaid.HandleAsync(
            new SucceededPayment(
                new OrderId(integrationEvent.OrderId.Value),
                integrationEvent.PaymentId.Value,
                integrationEvent.AmountInCents),
            cancellationToken);
    }
}
