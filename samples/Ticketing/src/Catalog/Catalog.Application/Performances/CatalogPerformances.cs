using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class CatalogPerformances(
    IPerformanceRepository performances,
    IPerformanceReadStore readStore
) : ICatalogPerformances
{
    public async Task<Result<PerformancePriceList, PerformanceErrors.NotFound>> GetPriceListAsync(
        PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(performanceId);

        return performance.ToPriceList();
    }

    public Task<IReadOnlyDictionary<PerformanceId, string>> GetTitlesAsync(
        IReadOnlyCollection<PerformanceId> performanceIds,
        CancellationToken cancellationToken) =>
        readStore.GetTitlesAsync(performanceIds, cancellationToken);
}
