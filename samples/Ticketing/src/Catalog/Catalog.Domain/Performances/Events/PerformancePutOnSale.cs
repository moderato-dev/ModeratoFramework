using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Domain;

namespace Catalog.Domain.Performances.Events;

public sealed record PerformancePutOnSale(
    PerformanceId PerformanceId,
    HallId HallId,
    PerformanceTitle Title,
    PerformanceTimes Times,
    IReadOnlyList<SeatInZone> Seats,
    PriceList PriceList
) : IDomainEvent;
