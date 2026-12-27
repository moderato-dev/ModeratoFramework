using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Infrastructure.Database.Seatings;

public sealed class SeatingRepository(
    ReservationsDbContext db,
    [FromKeyedServices(ReservationsNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : ISeatingRepository
{
    public Task<Seating?> GetAsync(PerformanceId performanceId, CancellationToken cancellationToken) =>
        // tracked: SaveAsync saves what changed
        db.Seatings.SingleOrDefaultAsync(s => s.Id == performanceId, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Seating seating, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(db.DequeueEvents(seating), outbox, cancellationToken);
        return await db.SaveAggregateAsync(seating, cancellationToken);
    }

    public async Task<IReadOnlyList<PerformanceId>> ListSellingAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await db.Seatings.AsNoTracking()
            .Where(s => s.ClosedReason == null && s.StartsAt > now)
            .OrderBy(s => s.StartsAt).ThenBy(s => s.Id)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
}
