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

/// <summary>Performances in <c>catalog.Performances</c>, whole aggregates, version-guarded; their events go to the outbox in the same save.</summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class PerformanceRepository(
    CatalogDbContext db, [FromKeyedServices(CatalogNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IPerformanceRepository
{
    /// <inheritdoc />
    public async Task<Performance?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var row = await db.Performances.AsNoTracking().SingleOrDefaultAsync(p => p.Id == performanceId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Performance performance, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(performance);
        var row = await db.Performances.SingleOrDefaultAsync(p => p.Id == performance.Id, cancellationToken);
        if (row is null)
        {
            if (performance.Version != 0) return new ConcurrencyConflictError();   // deleted since it was loaded
            row = new PerformanceRow { Id = performance.Id };
            db.Performances.Add(row);
        }

        row.ApplyFrom(performance);
        await dispatcher.DispatchAsync(performance.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(row, performance, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ScheduledSlot>> GetHallScheduleAsync(HallId hallId, PerformanceTimes times, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(times);
        var (from, to) = times.ClashWindow();
        var rows = await db.Performances.AsNoTracking()
            .Where(p => p.HallId == hallId && (p.State == PerformanceState.Draft || p.State == PerformanceState.OnSale))
            .Where(p => p.StartsAt < to && p.EndsAt > from)
            .Select(p => new { p.Id, p.StartsAt, p.EndsAt })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(p => new ScheduledSlot(p.Id, PerformanceTimes.FromStorage(p.StartsAt, p.EndsAt)))];
    }

    /// <inheritdoc />
    public Task<int> CountUpcomingInHallAsync(HallId hallId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Performances.CountAsync(
            p => p.HallId == hallId && (p.State == PerformanceState.Draft || p.State == PerformanceState.OnSale) && p.EndsAt > now,
            cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PerformanceId>> ListEndedOnSaleAsync(DateTimeOffset now, int maximum, CancellationToken cancellationToken) =>
        await db.Performances.AsNoTracking()
            .Where(p => p.State == PerformanceState.OnSale && p.EndsAt <= now)
            .OrderBy(p => p.EndsAt).ThenBy(p => p.Id)
            .Select(p => p.Id)
            .Take(maximum)
            .ToListAsync(cancellationToken);
}
