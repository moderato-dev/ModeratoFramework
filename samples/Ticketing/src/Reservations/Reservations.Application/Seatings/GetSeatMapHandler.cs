using Moderato.Results;
using Reservations.Application.Contracts.Seatings;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Application.Seatings;

/// <summary>
/// GetSeatMap: every seat's state now (a lapsed hold is free) and the current price per zone × ticket type.
/// </summary>
/// <param name="seatings">The seatings.</param>
/// <param name="priceLists">Catalog's price lists.</param>
/// <param name="time">The clock.</param>
public sealed class GetSeatMapHandler(
    ISeatingRepository seatings,
    CatalogPriceLists priceLists,
    TimeProvider time
)
{
    /// <summary>Reads the seat map.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The seat map, or not found (also another tenant's).</returns>
    public async Task<Result<SeatMapResponse, SeatingErrors.NotFound>> HandleAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken)
    {
        var seating = await seatings.GetAsync(performanceId, cancellationToken);
        if (seating is null)
            return new SeatingErrors.NotFound(performanceId);

        var priceList = await priceLists.GetAsync(performanceId, cancellationToken);
        var now = time.GetUtcNow();
        return seating.ToSeatMap(priceList, now);
    }
}
