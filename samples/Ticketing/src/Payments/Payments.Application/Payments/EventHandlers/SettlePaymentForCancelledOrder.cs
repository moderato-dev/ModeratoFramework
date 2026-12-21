using Moderato.Messaging.Abstractions;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;
using Reservations.Application.Contracts.Orders;

namespace Payments.Application.Payments.EventHandlers;

/// <summary>
/// The order was cancelled → a paid order (<see cref="OrderCancelledIntegrationEvent.PaymentId"/> set: the performance
/// was cancelled) is refunded; an unpaid one has its pending payment cancelled at the PSP
/// (<see cref="PendingPaymentCancellation"/>). A payment that failed (the order was cancelled because of it) is left
/// alone.
/// </summary>
/// <param name="payments">The payments.</param>
/// <param name="cancellation">The cancellation.</param>
public sealed class SettlePaymentForCancelledOrder(
    IPaymentRepository payments,
    PendingPaymentCancellation cancellation
) : IIntegrationEventHandler<OrderCancelledIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        OrderCancelledIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        if (integrationEvent.PaymentId is not { } paid)
            return await cancellation.CancelAsync(new OrderId(integrationEvent.OrderId.Value), cancellationToken);

        var payment = await payments.GetAsync(new PaymentId(paid), cancellationToken);
        if (payment is null)
            return MessageOutcome.From(new PaymentErrors.NotFound());

        var requested = payment.RequestRefund($"Order cancelled: {integrationEvent.Reason}");
        if (requested.IsFailure)
            return MessageOutcome.From(requested.Error);

        var saved = await payments.SaveAsync(payment, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
