using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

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
