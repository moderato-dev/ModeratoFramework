using Catalog.Application.Contracts.Halls;
using Moderato.Contracts;

namespace Catalog.Application.Halls.ListHalls;

/// <summary>Read side of halls (implemented in <c>Catalog.Infrastructure.Database</c>).</summary>
public interface IHallReadStore
{
    /// <summary>A page of the tenant's halls by name, then ID.</summary>
    /// <param name="query">Filter and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    Task<PagedResult<HallListItem>> ListAsync(ListHallsQuery query, CancellationToken cancellationToken);
}
