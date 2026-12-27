using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments.Events;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments.EventHandlers;

public sealed class OpenPaymentSession(
    IPaymentRepository payments,
    IPaymentProvider provider
) : IIntegrationEventHandler<PaymentStartedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        PaymentStartedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var payment = await payments.GetAsync(integrationEvent.PaymentId, cancellationToken);
        if (payment is null)
            return MessageOutcome.From(new PaymentErrors.NotFound());

        if (payment.State != PaymentState.Pending || payment.ProviderReference is not null)
            return MessageOutcome.Handled;

        var session = await provider.OpenSessionAsync(payment, cancellationToken);
        payment.AttachSession(session);
        var saved = await payments.SaveAsync(payment, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
