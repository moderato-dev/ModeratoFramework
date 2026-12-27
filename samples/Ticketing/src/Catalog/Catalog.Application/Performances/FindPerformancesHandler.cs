using Catalog.Application.Contracts.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Performances;

public sealed class FindPerformancesHandler(
    IPerformanceReadStore readStore
) : IQueryHandler<FindPerformancesQuery, PagedResult<PerformanceListItem>>
{
    public Task<PagedResult<PerformanceListItem>> HandleAsync(
        FindPerformancesQuery query,
        CancellationToken cancellationToken)
    {
        return readStore.FindAsync(query, cancellationToken);
    }
}
