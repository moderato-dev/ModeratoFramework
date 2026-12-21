using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

/// <summary>
/// Subscriber of <c>payments.payment-failed.v1</c>: maps the event and calls
/// <see cref="CancelOrderAfterFailedPayment"/>.
/// </summary>
/// <param name="cancelOrder">The use case.</param>
public sealed class RecordFailedPayment(
    CancelOrderAfterFailedPayment cancelOrder
) : IIntegrationEventHandler<PaymentFailedIntegrationEvent>
{
    /// <inheritdoc />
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
