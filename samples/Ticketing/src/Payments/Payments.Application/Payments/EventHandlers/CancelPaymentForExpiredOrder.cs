using Moderato.Messaging.Abstractions;
using Payments.Domain.Shared.Payments;
using Reservations.Application.Contracts.Orders;

namespace Payments.Application.Payments.EventHandlers;

/// <summary>
/// The order's hold lapsed before payment → its pending payment is cancelled at the PSP
/// (<see cref="PendingPaymentCancellation"/>).
/// </summary>
/// <param name="cancellation">The cancellation.</param>
public sealed class CancelPaymentForExpiredOrder(
    PendingPaymentCancellation cancellation
) : IIntegrationEventHandler<OrderExpiredIntegrationEvent>
{
    /// <inheritdoc />
    public Task<MessageOutcome> HandleAsync(
        OrderExpiredIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return cancellation.CancelAsync(new OrderId(integrationEvent.OrderId.Value), cancellationToken);
    }
}
