using Moderato.Messaging.Abstractions;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Payments;

public sealed class PendingPaymentCancellation(
    IPaymentRepository payments,
    IPaymentProvider provider,
    TimeProvider time
)
{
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
