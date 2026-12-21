using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

/// <summary>Catalog's implementation of <see cref="ICatalogPerformances"/> for other modules: read-only.</summary>
/// <param name="performances">The performances.</param>
public sealed class CatalogPerformances(
    IPerformanceRepository performances
) : ICatalogPerformances
{
    /// <inheritdoc />
    public async Task<Result<PerformancePriceList, PerformanceErrors.NotFound>> GetPriceListAsync(
        PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(performanceId);

        return new PerformancePriceList(performance.Id, performance.State, performance.PriceList.ToContract());
    }
}
