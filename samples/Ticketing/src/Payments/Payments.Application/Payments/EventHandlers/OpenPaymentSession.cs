using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments.EventHandlers;

/// <summary>
/// A payment started → its session at the PSP (idempotency key: the payment's ID, so a retry finds the same session).
/// Idempotent: a payment that already has a session, or is no longer pending (cancelled before the session opened), is
/// left alone. A PSP failure throws: the delivery is retried with backoff.
/// </summary>
/// <param name="payments">The payments.</param>
/// <param name="provider">The PSP.</param>
public sealed class OpenPaymentSession(
    IPaymentRepository payments,
    IPaymentProvider provider
) : IIntegrationEventHandler<PaymentStartedIntegrationEvent>
{
    /// <inheritdoc />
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
