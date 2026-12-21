using Catalog.Domain.Halls;
using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Halls;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Catalog.Infrastructure.Database.Halls;

public sealed class HallRepository(
    CatalogDbContext db,
    [FromKeyedServices(CatalogNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IHallRepository
{
    public Task<Hall?> GetAsync(HallId hallId, CancellationToken cancellationToken) =>
        // tracked: SaveAsync saves what changed
        db.Halls.SingleOrDefaultAsync(h => h.Id == hallId, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Hall hall, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(hall.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(hall, cancellationToken);
    }
}
