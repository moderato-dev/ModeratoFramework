using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments.EventHandlers;

public sealed class RefundAtProvider(
    IPaymentRepository payments,
    IPaymentProvider provider,
    TimeProvider time
) : IIntegrationEventHandler<RefundRequestedIntegrationEvent>
{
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
