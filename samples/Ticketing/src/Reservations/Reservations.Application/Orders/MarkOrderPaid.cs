using Moderato.Messaging.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

/// <summary>
/// Payment succeeded → the order is paid (its seats are sold and its discount code redeemed from the events), or the
/// payment is rejected (expired, cancelled, wrong amount, …: <c>reservations.order-payment-rejected.v1</c>, Payments
/// refunds). Idempotent per payment. The subscriber of <c>payments.payment-succeeded.v1</c> (in Payments' turn) maps
/// the event and calls this.
/// </summary>
/// <param name="orders">The orders.</param>
/// <param name="time">The clock.</param>
public sealed class MarkOrderPaid(
    IOrderRepository orders,
    TimeProvider time
)
{
    /// <summary>Records the payment.</summary>
    /// <param name="payment">The payment.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The message outcome: handled, retry on a conflict, rejected for an unknown order.</returns>
    public async Task<MessageOutcome> HandleAsync(SucceededPayment payment, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(payment.OrderId, cancellationToken);
        if (order is null)
            return MessageOutcome.From(new OrderErrors.NotFound(payment.OrderId));

        if (order.RecordPayment(payment.PaymentId, payment.AmountInCents, time) == PaymentOutcome.Duplicate)
            return MessageOutcome.Handled;

        var saved = await orders.SaveAsync(order, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
