using Catalog.Domain.Halls;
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

public sealed class PerformanceRepository(
    CatalogDbContext db,
    [FromKeyedServices(CatalogNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IPerformanceRepository
{
    public Task<Performance?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken) =>
        // tracked: SaveAsync saves what changed
        db.Performances.SingleOrDefaultAsync(p => p.Id == performanceId, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        Performance performance,
        CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(performance.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(performance, cancellationToken);
    }

    public Task<Result<ConcurrencyConflictError>> SaveScheduledAsync(
        Performance performance,
        Hall hall,
        CancellationToken cancellationToken)
    {
        // The hall's version guards its schedule: of two overlapping performances saved at once, the second conflicts.
        db.Entry(hall).Property(h => h.Version).CurrentValue = hall.Version + 1;
        return SaveAsync(performance, cancellationToken);
    }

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

    public Task<int> CountUpcomingInHallAsync(HallId hallId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Performances.CountAsync(
            p => p.HallId == hallId && (p.State == PerformanceState.Draft || p.State == PerformanceState.OnSale)
                && p.Times.End > now,
            cancellationToken);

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
