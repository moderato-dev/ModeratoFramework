using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

/// <summary>
/// SetPriceList: the version the caller saw, the price list at the edge, the hall's zones; then save.
/// </summary>
/// <param name="performances">The performances.</param>
/// <param name="halls">The halls (zones of the performance's hall).</param>
public sealed class SetPriceListHandler(
    IPerformanceRepository performances,
    IHallRepository halls
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="request">The prices.</param>
    /// <param name="expectedVersion">The version from <c>If-Match</c>.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The changed performance, or why it was refused.</returns>
    public async Task<Result<PerformanceResponse, SetPriceListError>> HandleAsync(
        PerformanceId performanceId,
        SetPriceListRequest request,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return (SetPriceListError)new PerformanceErrors.NotFound(performanceId);

        if (performance.Version != expectedVersion)
            return (SetPriceListError)new StaleVersionError(expectedVersion, performance.Version);

        var priceList = PriceList.Create(
            request.Prices.Select(price => new Price(price.Zone, price.TicketType, price.PriceInCents)));
        if (priceList.IsFailure)
            return (SetPriceListError)priceList.Error;

        var hall = await halls.GetAsync(performance.HallId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Hall {performance.HallId} of performance {performanceId} does not exist.");
        var set = performance.SetPriceList(priceList.Value, hall);
        if (set.IsFailure)
            return (SetPriceListError)set.Error;

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return (SetPriceListError)saved.Error;

        return performance.ToResponse();
    }
}
