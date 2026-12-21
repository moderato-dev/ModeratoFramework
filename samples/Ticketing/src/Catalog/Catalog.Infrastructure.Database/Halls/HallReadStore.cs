using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Catalog.Infrastructure.Database.Halls;

public sealed class HallReadStore(
    CatalogDbContext db
) : IHallReadStore
{
    public Task<PagedResult<HallListItem>> ListAsync(ListHallsQuery query, CancellationToken cancellationToken)
    {
        return db.Halls.AsNoTracking()
            .WhereIf(
                !string.IsNullOrWhiteSpace(query.Search),
                h => ((string)(object)h.Name).Contains(query.Search!.Trim()))
            .OrderBy(h => h.Name).ThenBy(h => h.Id)
            .ToPagedResultAsync(query, HallMappings.ToListItem, cancellationToken);
    }
}
