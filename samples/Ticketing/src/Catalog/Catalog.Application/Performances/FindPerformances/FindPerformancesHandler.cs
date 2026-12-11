using Catalog.Application.Contracts.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Performances.FindPerformances;

/// <summary>FindPerformances: a page of performances by hall, state and start range, by start, then ID.</summary>
/// <param name="readStore">The performances' read side.</param>
public sealed class FindPerformancesHandler(IPerformanceReadStore readStore)
{
    /// <summary>Reads a page.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public Task<PagedResult<PerformanceListItem>> HandleAsync(FindPerformancesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return readStore.FindAsync(query, cancellationToken);
    }
}
