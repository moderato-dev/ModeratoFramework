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
    public async Task<DiscountCode?> GetAsync(DiscountCodeId discountCodeId, CancellationToken cancellationToken)
    {
        var row = await db.DiscountCodes.AsNoTracking().SingleOrDefaultAsync(d => d.Id == discountCodeId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<DiscountCode?> FindByCodeAsync(string code, CancellationToken cancellationToken)
    {
        var row = await db.DiscountCodes.AsNoTracking().SingleOrDefaultAsync(d => d.Code == code, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(DiscountCode discountCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(discountCode);
        var row = await db.DiscountCodes.SingleOrDefaultAsync(d => d.Id == discountCode.Id, cancellationToken);
        if (row is null)
        {
            if (discountCode.Version != 0) return new ConcurrencyConflictError();
            row = new DiscountCodeRow { Id = discountCode.Id };
            db.DiscountCodes.Add(row);
        }

        row.ApplyFrom(discountCode);
        await dispatcher.DispatchAsync(discountCode.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(row, discountCode, cancellationToken);
    }
}
