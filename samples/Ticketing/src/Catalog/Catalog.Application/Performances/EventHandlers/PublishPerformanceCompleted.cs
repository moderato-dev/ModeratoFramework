using Catalog.Application.Contracts.Performances.Events;
using Catalog.Domain.Performances.Events;
using Moderato.Messaging.Abstractions;

namespace Catalog.Application.Performances.EventHandlers;

public sealed class PublishPerformanceCompleted : IDomainEventHandler<PerformanceCompleted>
{
    public ValueTask HandleAsync(PerformanceCompleted domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new PerformanceCompletedIntegrationEvent(
                domainEvent.PerformanceId,
                domainEvent.HallId,
                domainEvent.CompletedAt),
            domainEvent.PerformanceId.ToString());
        return ValueTask.CompletedTask;
    }
}
