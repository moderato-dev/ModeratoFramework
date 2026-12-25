using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Performances;

public interface IPerformanceReadStore
{
    Task<PagedResult<PerformanceListItem>> FindAsync(FindPerformancesQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<PerformanceId, string>> GetTitlesAsync(
        IReadOnlyCollection<PerformanceId> performanceIds,
        CancellationToken cancellationToken);
}
