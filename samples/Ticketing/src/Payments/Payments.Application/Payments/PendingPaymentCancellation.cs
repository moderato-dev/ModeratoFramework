using Moderato.Messaging.Abstractions;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Payments;

/// <summary>
/// Cancels an order's pending payment: at the PSP first (when its session is open), then here. When the PSP says the
/// buyer already completed the session, the payment stays pending: the notification follows (a success is then refunded
/// through Reservations' rejection). No payment, or one that is no longer pending: nothing to do. Shared by the
/// order-expired and order-cancelled subscribers.
/// </summary>
/// <param name="payments">The payments.</param>
/// <param name="provider">The PSP.</param>
/// <param name="time">The clock.</param>
public sealed class PendingPaymentCancellation(
    IPaymentRepository payments,
    IPaymentProvider provider,
    TimeProvider time
)
{
    /// <summary>Cancels the order's pending payment.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Handled, or retry on a conflict; a PSP failure throws (redelivered).</returns>
    public async Task<MessageOutcome> CancelAsync(OrderId orderId, CancellationToken cancellationToken)
    {
        var payment = await payments.FindByOrderAsync(orderId, cancellationToken);
        if (payment is null || payment.State != PaymentState.Pending)
            return MessageOutcome.Handled;

        if (payment.ProviderReference is not null
            && await provider.CancelSessionAsync(payment, cancellationToken) == SessionCancellation.AlreadyCompleted)
            return MessageOutcome.Handled;

        payment.Cancel(time);
        var saved = await payments.SaveAsync(payment, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
