using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.DiscountCodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Reservations.Infrastructure.Database.DiscountCodes;

/// <summary>Discount codes in <c>reservations.DiscountCodes</c>, whole aggregates, version-guarded; the code is unique per tenant.</summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class DiscountCodeRepository(
    ReservationsDbContext db, [FromKeyedServices(ReservationsNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IDiscountCodeRepository
{
    /// <inheritdoc />
    public Task<DiscountCode?> GetAsync(DiscountCodeId discountCodeId, CancellationToken cancellationToken) =>
        db.DiscountCodes.SingleOrDefaultAsync(d => d.Id == discountCodeId, cancellationToken);   // tracked: SaveAsync saves what changed

    /// <inheritdoc />
    public Task<DiscountCode?> FindByCodeAsync(string code, CancellationToken cancellationToken) =>
        db.DiscountCodes.SingleOrDefaultAsync(d => d.Code == code, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(DiscountCode discountCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(discountCode);
        await dispatcher.DispatchAsync(discountCode.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(discountCode, cancellationToken);
    }
}
