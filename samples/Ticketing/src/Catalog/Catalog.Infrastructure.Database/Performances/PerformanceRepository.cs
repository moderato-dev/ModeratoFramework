using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Catalog.Infrastructure.Database.Performances;

/// <summary>
/// Performances in <c>catalog.Performances</c>, whole aggregates, version-guarded; their events go to the outbox in the
/// same save.
/// </summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class PerformanceRepository(
    CatalogDbContext db,
    [FromKeyedServices(CatalogNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IPerformanceRepository
{
    /// <inheritdoc />
    public Task<Performance?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken) =>
        // tracked: SaveAsync saves what changed
        db.Performances.SingleOrDefaultAsync(p => p.Id == performanceId, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        Performance performance,
        CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(performance.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(performance, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ScheduledSlot>> GetHallScheduleAsync(
        HallId hallId,
        PerformanceTimes times,
        CancellationToken cancellationToken)
    {
        var (from, to) = times.ClashWindow();
        var rows = await db.Performances.AsNoTracking()
            .Where(p => p.HallId == hallId && (p.State == PerformanceState.Draft || p.State == PerformanceState.OnSale))
            .Where(p => p.Times.Start < to && p.Times.End > from)
            .Select(p => new { p.Id, p.Times.Start, p.Times.End })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(p => new ScheduledSlot(p.Id, PerformanceTimes.FromStorage(p.Start, p.End)))];
    }

    /// <inheritdoc />
    public Task<int> CountUpcomingInHallAsync(HallId hallId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Performances.CountAsync(
            p => p.HallId == hallId && (p.State == PerformanceState.Draft || p.State == PerformanceState.OnSale)
                && p.Times.End > now,
            cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PerformanceId>> ListEndedOnSaleAsync(
        DateTimeOffset now,
        int maximum,
        CancellationToken cancellationToken) =>
        await db.Performances.AsNoTracking()
            .Where(p => p.State == PerformanceState.OnSale && p.Times.End <= now)
            .OrderBy(p => p.Times.End).ThenBy(p => p.Id)
            .Select(p => p.Id)
            .Take(maximum)
            .ToListAsync(cancellationToken);
}
