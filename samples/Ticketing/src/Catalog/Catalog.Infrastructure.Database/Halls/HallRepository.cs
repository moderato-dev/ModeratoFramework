using Catalog.Domain.Halls;
using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Halls;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Catalog.Infrastructure.Database.Halls;

/// <summary>Halls in <c>catalog.Halls</c>, whole aggregates, version-guarded.</summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class HallRepository(
    CatalogDbContext db, [FromKeyedServices(CatalogNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IHallRepository
{
    /// <inheritdoc />
    public async Task<Hall?> GetAsync(HallId hallId, CancellationToken cancellationToken)
    {
        var row = await db.Halls.AsNoTracking().SingleOrDefaultAsync(h => h.Id == hallId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Hall hall, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hall);
        var row = await db.Halls.SingleOrDefaultAsync(h => h.Id == hall.Id, cancellationToken);
        if (row is null)
        {
            if (hall.Version != 0) return new ConcurrencyConflictError();   // deleted since it was loaded
            row = new HallRow { Id = hall.Id };
            db.Halls.Add(row);
        }

        row.ApplyFrom(hall);
        await dispatcher.DispatchAsync(hall.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(row, hall, cancellationToken);
    }
}
