using Catalog.Application.Contracts.Halls.Queries;
using Catalog.Application.Contracts.Halls.Responses;
using Moderato.Contracts;

namespace Catalog.Application.Halls;

public sealed class ListHallsHandler(
    IHallReadStore readStore
) : IQueryHandler<ListHallsQuery, PagedResult<HallListItem>>
{
    public Task<PagedResult<HallListItem>> HandleAsync(
        ListHallsQuery query,
        CancellationToken cancellationToken)
    {
        return readStore.ListAsync(query, cancellationToken);
    }
}
