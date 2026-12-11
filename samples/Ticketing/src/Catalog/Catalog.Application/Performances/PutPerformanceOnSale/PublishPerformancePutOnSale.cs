using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Moderato.Messaging.Abstractions;

namespace Catalog.Application.Performances.PutPerformanceOnSale;

/// <summary>Domain event → <see cref="PerformancePutOnSaleIntegrationEvent"/> in the outbox (partition: the performance).</summary>
public sealed class PublishPerformancePutOnSale : IDomainEventHandler<PerformancePutOnSale>
{
    /// <inheritdoc />
    public ValueTask HandleAsync(PerformancePutOnSale domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Publish(new PerformancePutOnSaleIntegrationEvent(
            domainEvent.PerformanceId,
            domainEvent.HallId,
            domainEvent.Title.Value,
            domainEvent.Times.Start,
            domainEvent.Times.End,
            [.. domainEvent.Seats.Select(seat => new PerformanceSeat(seat.ZoneName, seat.RowLabel, seat.SeatLabel))],
            PerformanceMapping.ToContract(domainEvent.PriceList)), domainEvent.PerformanceId.ToString());
        return ValueTask.CompletedTask;
    }
}
