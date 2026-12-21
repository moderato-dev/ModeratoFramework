using Moderato.Messaging.Abstractions;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments.Events;

namespace Payments.Application.Payments.EventHandlers;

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
