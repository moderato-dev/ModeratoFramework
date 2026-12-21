using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances.Events;
using Moderato.Messaging.Abstractions;

namespace Catalog.Application.Performances.EventHandlers;

/// <summary>Domain event → <see cref="PerformanceCompletedIntegrationEvent"/> in the outbox (partition: the performance).</summary>
public sealed class PublishPerformanceCompleted : IDomainEventHandler<PerformanceCompleted>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PerformanceCompleted domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new PerformanceCompletedIntegrationEvent(domainEvent.PerformanceId, domainEvent.HallId, domainEvent.CompletedAt),
            domainEvent.PerformanceId.ToString());
        return ValueTask.CompletedTask;
    }
}
