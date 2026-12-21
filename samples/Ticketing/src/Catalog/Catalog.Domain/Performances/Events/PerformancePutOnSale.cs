using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Domain;

namespace Catalog.Domain.Performances.Events;

/// <summary>
/// Tickets for the performance went on sale: everything a seller needs, the seats of the hall and the price list.
/// </summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="HallId">Its hall.</param>
/// <param name="Title">Its title.</param>
/// <param name="Times">When it takes place.</param>
/// <param name="Seats">Every seat of the hall with its zone.</param>
/// <param name="PriceList">The (complete) price list.</param>
public sealed record PerformancePutOnSale(
    PerformanceId PerformanceId,
    HallId HallId,
    PerformanceTitle Title,
    PerformanceTimes Times,
    IReadOnlyList<SeatInZone> Seats,
    PriceList PriceList) : IDomainEvent;
