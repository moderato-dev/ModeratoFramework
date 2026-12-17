using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Moderato.Messaging.Abstractions;

namespace Payments.Application.Payments.RecordNotification;

/// <summary>Domain event → <see cref="PaymentFailedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishPaymentFailed : IDomainEventHandler<PaymentFailed>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PaymentFailed domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new PaymentFailedIntegrationEvent(domainEvent.OrderId, domainEvent.PaymentId, domainEvent.Reason, domainEvent.FailedAt), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
