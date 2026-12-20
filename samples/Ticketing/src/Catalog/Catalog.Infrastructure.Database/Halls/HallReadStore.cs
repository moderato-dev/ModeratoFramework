using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls.ListHalls;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Catalog.Infrastructure.Database.Halls;

/// <summary>Lists of halls straight from <c>catalog.Halls</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class HallReadStore(CatalogDbContext db) : IHallReadStore
{
    /// <inheritdoc />
    public Task<PagedResult<HallListItem>> ListAsync(ListHallsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return db.Halls.AsNoTracking()
            .WhereIf(!string.IsNullOrWhiteSpace(query.Search), h => ((string)(object)h.Name).Contains(query.Search!.Trim()))
            .OrderBy(h => h.Name).ThenBy(h => h.Id)
            .ToPagedResultAsync(query, h => new HallListItem { HallId = h.Id, Name = h.Name.Value, Capacity = h.Capacity }, cancellationToken);
    }
}
