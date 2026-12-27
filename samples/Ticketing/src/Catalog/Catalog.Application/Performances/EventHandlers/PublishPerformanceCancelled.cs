using Catalog.Application.Contracts.Performances.Events;
using Catalog.Domain.Performances.Events;
using Moderato.Messaging.Abstractions;

namespace Catalog.Application.Performances.EventHandlers;

public sealed class PublishPerformanceCancelled : IDomainEventHandler<PerformanceCancelled>
{
    public ValueTask HandleAsync(PerformanceCancelled domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(new PerformanceCancelledIntegrationEvent(
            domainEvent.PerformanceId,
            domainEvent.HallId,
            domainEvent.CancelledAt,
            domainEvent.IsCancelledWhileOnSale), domainEvent.PerformanceId.ToString());
        return ValueTask.CompletedTask;
    }
}
