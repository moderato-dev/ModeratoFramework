using Reservations.Application.Contracts.Seatings;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;
using Moderato.Results;

namespace Reservations.Application.Seatings.GetSeatMap;

/// <summary>GetSeatMap: every seat's state now (a lapsed hold is free) and the current price per zone × ticket type.</summary>
/// <param name="seatings">The seatings.</param>
/// <param name="priceLists">Catalog's price lists.</param>
/// <param name="time">The clock.</param>
public sealed class GetSeatMapHandler(ISeatingRepository seatings, CatalogPriceLists priceLists, TimeProvider time)
{
    /// <summary>Reads the seat map.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The seat map, or not found (also another tenant's).</returns>
    public async Task<Result<SeatMapResponse, SeatingNotFoundError>> HandleAsync(PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var seating = await seatings.GetAsync(performanceId, cancellationToken);
        if (seating is null) return new SeatingNotFoundError(performanceId);
        var priceList = await priceLists.GetAsync(performanceId, cancellationToken);
        var now = time.GetUtcNow();
        return new SeatMapResponse
        {
            PerformanceId = seating.Id,
            StartsAt = seating.StartsAt,
            PriceLevel = seating.PriceLevel,
            OccupancyPercentage = (int)Math.Floor(seating.OccupancyAt(now) * 100),
            ClosedReason = seating.ClosedReason ?? (now >= seating.StartsAt ? SalesClosedReason.Started : null),
            Seats = [.. seating.Seats.Select(seat => new SeatMapSeat { Seat = seat.Label, Row = seat.Row, Zone = seat.Zone, State = seat.StateAt(now) })],
            Prices = [.. (priceList?.Prices.All ?? []).OrderBy(price => price.Zone, StringComparer.Ordinal).ThenBy(price => price.TicketType).Select(price => new SeatMapPrice
            {
                Zone = price.Zone, TicketType = price.TicketType, PriceInCents = DemandPricingPolicy.UnitPrice(price.PriceInCents, seating.PriceLevel),
            })],
            Version = seating.Version,
        };
    }
}
