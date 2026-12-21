using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>
/// Subscriber of <c>payments.payment-succeeded.v1</c>: maps the event and calls <see cref="MarkOrderPaid"/>.
/// </summary>
/// <param name="markOrderPaid">The use case.</param>
public sealed class RecordSucceededPayment(
    MarkOrderPaid markOrderPaid
) : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
{
    /// <inheritdoc />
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
