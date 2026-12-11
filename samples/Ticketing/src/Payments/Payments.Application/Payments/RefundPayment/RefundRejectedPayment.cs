using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Reservations.Application.Contracts.Orders;
using Moderato.Messaging.Abstractions;

namespace Payments.Application.Payments.RefundPayment;

/// <summary>
/// Reservations did not accept a successful payment (the order expired, was cancelled or paid already) → it is refunded. Idempotent:
/// a refund asked for or done already changes nothing.
/// </summary>
/// <param name="payments">The payments.</param>
public sealed class RefundRejectedPayment(IPaymentRepository payments) : IIntegrationEventHandler<OrderPaymentRejectedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(OrderPaymentRejectedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var payment = await payments.GetAsync(new PaymentId(integrationEvent.PaymentId), cancellationToken);
        if (payment is null) return MessageOutcome.Reject(new PaymentNotFoundError());
        var requested = payment.RequestRefund($"Payment rejected by the order: {integrationEvent.Reason}");
        if (requested.IsFailure) return MessageOutcome.Reject(requested.Error);
        var saved = await payments.SaveAsync(payment, cancellationToken);
        return saved.Match(() => MessageOutcome.Handled, MessageOutcome.Retry);
    }
}
