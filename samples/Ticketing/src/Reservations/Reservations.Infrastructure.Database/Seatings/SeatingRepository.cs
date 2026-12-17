using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.Seatings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Reservations.Infrastructure.Database.Seatings;

/// <summary>Seatings in <c>reservations.Seatings</c>, whole aggregates, version-guarded (two holds of one seat: one wins, the other conflicts).</summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class SeatingRepository(
    ReservationsDbContext db, [FromKeyedServices(ReservationsNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : ISeatingRepository
{
    /// <inheritdoc />
    public async Task<Seating?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var row = await db.Seatings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == performanceId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Seating seating, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(seating);
        var row = await db.Seatings.SingleOrDefaultAsync(s => s.Id == seating.Id, cancellationToken);
        if (row is null)
        {
            if (seating.Version != 0) return new ConcurrencyConflictError();
            row = new SeatingRow { Id = seating.Id };
            db.Seatings.Add(row);
        }

        row.ApplyFrom(seating);
        await dispatcher.DispatchAsync(seating.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(row, seating, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PerformanceId>> ListSellingAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Seatings.AsNoTracking()
            .Where(s => s.ClosedReason == null && s.StartsAt > now)
            .OrderBy(s => s.StartsAt).ThenBy(s => s.Id)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
}
