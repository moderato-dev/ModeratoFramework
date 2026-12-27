using Reservations.Application.Contracts.Seatings.Responses;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings;

public static class SeatingMappings
{
    public static SeatMapResponse ToSeatMap(
        this Seating seating,
        CatalogPriceList? priceList,
        int maxSeatsPerOrder,
        DateTimeOffset now) =>
        new()
    {
        PerformanceId = seating.Id,
        StartsAt = seating.StartsAt,
        PriceLevel = seating.PriceLevel,
        OccupancyPercentage = (int)Math.Floor(seating.OccupancyAt(now) * 100),
        MaxSeatsPerOrder = maxSeatsPerOrder,
        ClosedReason = seating.ClosedReason ?? (now >= seating.StartsAt ? SalesClosedReason.Started : null),
        Seats = [
            .. seating.Seats.Select(
                seat => new SeatMapSeat {
                    Seat = seat.Label,
                    Row = seat.Row,
                    Zone = seat.Zone,
                    State = seat.StateAt(now)
                })
        ],
        Prices = [.. (priceList?.Prices.All ?? []).OrderBy(price => price.Zone, StringComparer.Ordinal).ThenBy(
            price => price.TicketType).Select(price => new SeatMapPrice
        {
            Zone = price.Zone,
            TicketType = price.TicketType,
            PriceInCents = DemandPricingPolicy.UnitPrice(price.PriceInCents, seating.PriceLevel),
        })],
        Version = seating.Version,
    };
}
