using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances.Events;
using Moderato.Messaging.Abstractions;

namespace Catalog.Application.Performances.EventHandlers;

/// <summary>Domain event → <see cref="PerformanceCancelledIntegrationEvent"/> in the outbox (partition: the performance).</summary>
public sealed class PublishPerformanceCancelled : IDomainEventHandler<PerformanceCancelled>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PerformanceCancelled domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new PerformanceCancelledIntegrationEvent(
            domainEvent.PerformanceId, domainEvent.HallId, domainEvent.CancelledAt, domainEvent.IsCancelledWhileOnSale), domainEvent.PerformanceId.ToString());
        return ValueTask.CompletedTask;
    }
}
