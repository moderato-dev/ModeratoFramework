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
    public Task<Seating?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken) =>
        db.Seatings.SingleOrDefaultAsync(s => s.Id == performanceId, cancellationToken);   // tracked: SaveAsync saves what changed

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Seating seating, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(seating);
        await dispatcher.DispatchAsync(seating.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(seating, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PerformanceId>> ListSellingAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Seatings.AsNoTracking()
            .Where(s => s.ClosedReason == null && s.StartsAt > now)
            .OrderBy(s => s.StartsAt).ThenBy(s => s.Id)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
}
