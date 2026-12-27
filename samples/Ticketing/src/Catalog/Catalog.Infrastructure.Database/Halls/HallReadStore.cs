using Catalog.Application.Contracts.Halls.Queries;
using Catalog.Application.Contracts.Halls.Responses;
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
        var halls = db.Halls.AsNoTracking()
            .WhereIf(
                !string.IsNullOrWhiteSpace(query.Search),
                h => ((string)(object)h.Name).Contains(query.Search!.Trim()));
        var sorted = query.Sort switch
        {
            HallSort.Capacity => halls.OrderBy(h => h.Capacity, query.Direction),
            _ => halls.OrderBy(h => h.Name, query.Direction),
        };
        return sorted.ThenBy(h => h.Id)
            .ToPagedResultAsync(query, HallMappings.ToListItem, cancellationToken);
    }
}
