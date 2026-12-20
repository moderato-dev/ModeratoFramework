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
    public Task<Hall?> GetAsync(HallId hallId, CancellationToken cancellationToken) =>
        db.Halls.SingleOrDefaultAsync(h => h.Id == hallId, cancellationToken);   // tracked: SaveAsync saves what changed

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Hall hall, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hall);
        await dispatcher.DispatchAsync(hall.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(hall, cancellationToken);
    }
}
