using Moderato.Messaging.Abstractions;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;
using Reservations.Application.Contracts.Orders;

namespace Payments.Application.Payments.EventHandlers;

/// <summary>
/// Reservations did not accept a successful payment (the order expired, was cancelled or paid already) → it is
/// refunded. Idempotent: a refund asked for or done already changes nothing.
/// </summary>
/// <param name="payments">The payments.</param>
public sealed class RefundRejectedPayment(
    IPaymentRepository payments
) : IIntegrationEventHandler<OrderPaymentRejectedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        OrderPaymentRejectedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var payment = await payments.GetAsync(new PaymentId(integrationEvent.PaymentId), cancellationToken);
        if (payment is null)
            return MessageOutcome.From(new PaymentErrors.NotFound());

        var requested = payment.RequestRefund($"Payment rejected by the order: {integrationEvent.Reason}");
        if (requested.IsFailure)
            return MessageOutcome.From(requested.Error);

        var saved = await payments.SaveAsync(payment, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
