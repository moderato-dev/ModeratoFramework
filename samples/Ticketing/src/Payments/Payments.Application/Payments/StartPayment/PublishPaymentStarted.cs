using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Moderato.Messaging.Abstractions;

namespace Payments.Application.Payments.StartPayment;

/// <summary>Domain event → <see cref="PaymentStartedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishPaymentStarted : IDomainEventHandler<PaymentStarted>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PaymentStarted domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new PaymentStartedIntegrationEvent(domainEvent.PaymentId, domainEvent.OrderId), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
