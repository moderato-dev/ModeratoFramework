using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments.EventHandlers;

/// <summary>
/// A refund was asked for → the PSP pays it back (idempotency key per payment: a retry is the same refund), then the
/// payment is refunded (<c>payments.payment-refunded.v1</c>). Idempotent: a refunded payment is left alone. A PSP
/// failure throws (redelivered).
/// </summary>
/// <param name="payments">The payments.</param>
/// <param name="provider">The PSP.</param>
/// <param name="time">The clock.</param>
public sealed class RefundAtProvider(
    IPaymentRepository payments,
    IPaymentProvider provider,
    TimeProvider time
) : IIntegrationEventHandler<RefundRequestedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        RefundRequestedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var payment = await payments.GetAsync(integrationEvent.PaymentId, cancellationToken);
        if (payment is null)
            return MessageOutcome.From(new PaymentErrors.NotFound());

        if (payment.State != PaymentState.Succeeded || !payment.IsRefundRequested)
            return MessageOutcome.Handled;

        var reference = await provider.RefundAsync(payment, cancellationToken);
        payment.CompleteRefund(reference, time);
        var saved = await payments.SaveAsync(payment, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
