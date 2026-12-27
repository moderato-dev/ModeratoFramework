using Catalog.Application.Contracts.Halls.Queries;
using Catalog.Application.Contracts.Halls.Responses;
using Moderato.Contracts;

namespace Catalog.Application.Halls;

public interface IHallReadStore
{
    Task<PagedResult<HallListItem>> ListAsync(ListHallsQuery query, CancellationToken cancellationToken);
}
