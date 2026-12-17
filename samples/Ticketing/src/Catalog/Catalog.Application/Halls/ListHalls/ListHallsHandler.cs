using Catalog.Application.Contracts.Halls;
using Moderato.Contracts;

namespace Catalog.Application.Halls.ListHalls;

/// <summary>ListHalls: a page of halls by name, then ID.</summary>
/// <param name="readStore">The halls' read side.</param>
public sealed class ListHallsHandler(IHallReadStore readStore)
{
    /// <summary>Reads a page.</summary>
    /// <param name="query">Filter and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public Task<PagedResult<HallListItem>> HandleAsync(ListHallsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return readStore.ListAsync(query, cancellationToken);
    }
}
