using Catalog.Application.Contracts.Performances.Events;
using Catalog.Domain.Performances.Events;
using Moderato.Messaging.Abstractions;

namespace Catalog.Application.Performances.EventHandlers;

public sealed class PublishPerformancePutOnSale : IDomainEventHandler<PerformancePutOnSale>
{
    public ValueTask HandleAsync(PerformancePutOnSale domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(new PerformancePutOnSaleIntegrationEvent(
            domainEvent.PerformanceId,
            domainEvent.HallId,
            domainEvent.Title.Value,
            domainEvent.Times.Start,
            domainEvent.Times.End,
            [.. domainEvent.Seats.Select(seat => new PerformanceSeat(seat.ZoneName, seat.RowLabel, seat.SeatLabel))],
            domainEvent.PriceList.ToContract()), domainEvent.PerformanceId.ToString());
        return ValueTask.CompletedTask;
    }
}
