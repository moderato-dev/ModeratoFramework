using Catalog.Application.Contracts.Performances;
using Catalog.Application.Performances.FindPerformances;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Catalog.Infrastructure.Database.Performances;

/// <summary>Lookups of performances straight from <c>catalog.Performances</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class PerformanceReadStore(CatalogDbContext db) : IPerformanceReadStore
{
    /// <inheritdoc />
    public Task<PagedResult<PerformanceListItem>> FindAsync(FindPerformancesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return db.Performances.AsNoTracking()
            .WhereIf(query.HallId is not null, p => p.HallId == query.HallId)
            .WhereIf(query.State is not null, p => p.State == query.State)
            .WhereIf(query.StartsFrom is not null, p => p.Times.Start >= query.StartsFrom)
            .WhereIf(query.StartsBefore is not null, p => p.Times.Start < query.StartsBefore)
            .OrderBy(p => p.Times.Start).ThenBy(p => p.Id)
            .ToPagedResultAsync(query, p => new PerformanceListItem
            {
                PerformanceId = p.Id,
                HallId = p.HallId,
                Title = p.Title.Value,
                StartsAt = p.Times.Start,
                EndsAt = p.Times.End,
                State = p.State,
            }, cancellationToken);
    }
}
