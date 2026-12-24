using Microsoft.Extensions.Options;
using Moderato.Results;
using Reservations.Application.Contracts.Seatings;
using Reservations.Application.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Application.Seatings;

public sealed class GetSeatMapHandler(
    ISeatingRepository seatings,
    CatalogPriceLists priceLists,
    IOptionsSnapshot<OrderSettings> settings,
    TimeProvider time
)
{
    public async Task<Result<SeatMapResponse, SeatingErrors.NotFound>> HandleAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken)
    {
        var seating = await seatings.GetAsync(performanceId, cancellationToken);
        if (seating is null)
            return new SeatingErrors.NotFound(performanceId);

        var priceList = await priceLists.GetAsync(performanceId, cancellationToken);
        var now = time.GetUtcNow();
        return seating.ToSeatMap(priceList, settings.Value.MaxSeatsPerOrder, now);
    }
}
