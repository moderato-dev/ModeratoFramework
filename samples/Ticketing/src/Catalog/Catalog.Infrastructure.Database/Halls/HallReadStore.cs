using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls.ListHalls;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Catalog.Infrastructure.Database.Halls;

/// <summary>Lists of halls straight from <c>catalog.Halls</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class HallReadStore(CatalogDbContext db) : IHallReadStore
{
    /// <inheritdoc />
    public async Task<PagedResult<HallListItem>> ListAsync(ListHallsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var halls = db.Halls.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search)) halls = halls.Where(h => h.Name.Contains(query.Search.Trim()));

        var total = await halls.LongCountAsync(cancellationToken);
        var items = await halls
            .OrderBy(h => h.Name).ThenBy(h => h.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(h => new HallListItem { HallId = h.Id, Name = h.Name, Capacity = h.Capacity })
            .ToListAsync(cancellationToken);
        return PagedResult.Create(items, query, total);
    }
}
