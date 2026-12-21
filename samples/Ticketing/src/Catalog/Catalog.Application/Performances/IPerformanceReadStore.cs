using Catalog.Application.Contracts.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Performances;

public interface IPerformanceReadStore
{
    Task<PagedResult<PerformanceListItem>> FindAsync(FindPerformancesQuery query, CancellationToken cancellationToken);
}
