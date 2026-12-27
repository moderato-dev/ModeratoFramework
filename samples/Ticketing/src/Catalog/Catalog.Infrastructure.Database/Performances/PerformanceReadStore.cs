using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Catalog.Infrastructure.Database.Performances;

public sealed class PerformanceReadStore(
    CatalogDbContext db
) : IPerformanceReadStore
{
    public Task<PagedResult<PerformanceListItem>> FindAsync(
        FindPerformancesQuery query,
        CancellationToken cancellationToken)
    {
        return db.Performances.AsNoTracking()
            .WhereIf(query.HallId is not null, p => p.HallId == query.HallId)
            .WhereIf(query.State is not null, p => p.State == query.State)
            .WhereIf(query.StartsFrom is not null, p => p.Times.Start >= query.StartsFrom)
            .WhereIf(query.StartsBefore is not null, p => p.Times.Start < query.StartsBefore)
            .OrderBy(p => p.Times.Start).ThenBy(p => p.Id)
            .ToPagedResultAsync(query, PerformanceMappings.ToListItem, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<PerformanceId, string>> GetTitlesAsync(
        IReadOnlyCollection<PerformanceId> performanceIds,
        CancellationToken cancellationToken)
    {
        if (performanceIds.Count == 0)
            return new Dictionary<PerformanceId, string>();

        var ids = performanceIds.ToList();
        return await db.Performances.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, Title = p.Title.Value })
            .ToDictionaryAsync(p => p.Id, p => p.Title, cancellationToken);
    }
}
