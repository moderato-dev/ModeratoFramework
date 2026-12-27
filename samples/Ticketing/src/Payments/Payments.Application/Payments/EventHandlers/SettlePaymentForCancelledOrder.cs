using Moderato.Messaging.Abstractions;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;
using Reservations.Application.Contracts.Orders.Events;

namespace Payments.Application.Payments.EventHandlers;

public sealed class SettlePaymentForCancelledOrder(
    IPaymentRepository payments,
    PendingPaymentCancellation cancellation
) : IIntegrationEventHandler<OrderCancelledIntegrationEvent>
{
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
