using Catalog.Application.Contracts.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Performances.FindPerformances;

/// <summary>Read side of performances (implemented in <c>Catalog.Infrastructure.Database</c>).</summary>
public interface IPerformanceReadStore
{
    /// <summary>A page of the tenant's performances matching the filters, by start, then ID.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    Task<PagedResult<PerformanceListItem>> FindAsync(FindPerformancesQuery query, CancellationToken cancellationToken);
}
