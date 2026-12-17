using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.FindPerformances;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Catalog.Infrastructure.Database.Performances;

/// <summary>Lookups of performances straight from <c>catalog.Performances</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class PerformanceReadStore(CatalogDbContext db) : IPerformanceReadStore
{
    /// <inheritdoc />
    public async Task<PagedResult<PerformanceListItem>> FindAsync(FindPerformancesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var performances = db.Performances.AsNoTracking();
        if (query.HallId is { } hallId) performances = performances.Where(p => p.HallId == hallId);
        if (query.State is { } state) performances = performances.Where(p => p.State == state);
        if (query.StartsFrom is { } from) performances = performances.Where(p => p.StartsAt >= from);
        if (query.StartsBefore is { } before) performances = performances.Where(p => p.StartsAt < before);

        var total = await performances.LongCountAsync(cancellationToken);
        var items = await performances
            .OrderBy(p => p.StartsAt).ThenBy(p => p.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(p => new PerformanceListItem
            {
                PerformanceId = p.Id,
                HallId = p.HallId,
                Title = p.Title,
                StartsAt = p.StartsAt,
                EndsAt = p.EndsAt,
                State = p.State,
            })
            .ToListAsync(cancellationToken);
        return PagedResult.Create(items, query, total);
    }
}
