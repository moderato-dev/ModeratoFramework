using Moderato.Messaging.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

/// <summary>
/// Payment failed → the order awaiting it is cancelled (<see cref="CancellationReason.PaymentFailed"/>) and its seats
/// released from the event. Idempotent: any other order is left alone. The subscriber of
/// <c>payments.payment-failed.v1</c> maps the event and calls this.
/// </summary>
/// <param name="orders">The orders.</param>
/// <param name="time">The clock.</param>
public sealed class CancelOrderAfterFailedPayment(
    IOrderRepository orders,
    TimeProvider time
)
{
    /// <summary>Records the failure.</summary>
    /// <param name="payment">The failed payment.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The message outcome: handled, retry on a conflict, rejected for an unknown order.</returns>
    public async Task<MessageOutcome> HandleAsync(FailedPayment payment, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(payment.OrderId, cancellationToken);
        if (order is null)
            return MessageOutcome.From(new OrderErrors.NotFound(payment.OrderId));

        if (!order.RecordPaymentFailure(time))
            return MessageOutcome.Handled;

        var saved = await orders.SaveAsync(order, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
