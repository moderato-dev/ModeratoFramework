using Microsoft.Extensions.Options;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Seatings.Responses;
using Reservations.Application.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Application.Seatings;

public sealed record GetSeatMapQuery(
    PerformanceId PerformanceId
) : IQuery<Result<SeatMapResponse, SeatingErrors.NotFound>>;

public sealed class GetSeatMapHandler(
    ISeatingRepository seatings,
    CatalogPriceLists priceLists,
    IOptionsSnapshot<OrderSettings> settings,
    TimeProvider time
) : IQueryHandler<GetSeatMapQuery, Result<SeatMapResponse, SeatingErrors.NotFound>>
{
    public async Task<Result<SeatMapResponse, SeatingErrors.NotFound>> HandleAsync(
        GetSeatMapQuery query,
        CancellationToken cancellationToken)
    {
        var seating = await seatings.GetAsync(query.PerformanceId, cancellationToken);
        if (seating is null)
            return new SeatingErrors.NotFound(query.PerformanceId);

        var priceList = await priceLists.GetAsync(query.PerformanceId, cancellationToken);
        var now = time.GetUtcNow();
        return seating.ToSeatMap(priceList, settings.Value.MaxSeatsPerOrder, now);
    }
}
