using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class SetPriceListHandler(
    IPerformanceRepository performances,
    IHallRepository halls
)
{
    public async Task<Result<PerformanceResponse, SetPriceListError>> HandleAsync(
        PerformanceId performanceId,
        SetPriceListRequest request,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(performanceId);

        if (performance.Version != expectedVersion)
            return new StaleVersionError(expectedVersion, performance.Version);

        var priceList = PriceList.Create(
            request.Prices.Select(price => new Price(price.Zone, price.TicketType, price.PriceInCents)));
        if (priceList.IsFailure)
            return priceList.Failure;

        var hall = await halls.GetAsync(performance.HallId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Hall {performance.HallId} of performance {performanceId} does not exist.");
        var set = performance.SetPriceList(priceList.Value, hall);
        if (set.IsFailure)
            return set.Failure;

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return performance.ToResponse();
    }
}
