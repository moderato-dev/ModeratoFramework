using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Moderato.Messaging.Abstractions;

namespace Payments.Application.Payments.RefundPayment;

/// <summary>Domain event → <see cref="RefundRequestedIntegrationEvent"/> in the outbox (partition: the order).</summary>
public sealed class PublishRefundRequested : IDomainEventHandler<RefundRequested>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(RefundRequested domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new RefundRequestedIntegrationEvent(domainEvent.PaymentId, domainEvent.OrderId, domainEvent.Reason), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}
