using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Contracts.Performances.Events;

/// <summary>
/// <c>catalog.performance-put-on-sale.v1</c>: tickets for a performance are on sale. Carries everything a seller needs
/// to build its seating and prices without calling Catalog back: every seat of the hall with its zone, and the complete
/// price list (every zone × ticket type). The price list and the times no longer change; partition key = performance
/// ID.
/// </summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="HallId">Its hall.</param>
/// <param name="Title">The title at the moment it went on sale (it may still change; not a key).</param>
/// <param name="StartsAt">The start, UTC.</param>
/// <param name="EndsAt">The end, UTC.</param>
/// <param name="Seats">Every seat of the hall, in layout order.</param>
/// <param name="Prices">The complete price list.</param>
public sealed record PerformancePutOnSaleIntegrationEvent(
    PerformanceId PerformanceId,
    HallId HallId,
    string Title,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    IReadOnlyList<PerformanceSeat> Seats,
    IReadOnlyList<PerformancePrice> Prices
) : IIntegrationEvent<PerformancePutOnSaleIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "catalog.performance-put-on-sale.v1";
}
