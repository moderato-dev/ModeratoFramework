using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Infrastructure.Database.DiscountCodes;

public sealed class DiscountCodeRepository(
    ReservationsDbContext db,
    [FromKeyedServices(ReservationsNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IDiscountCodeRepository
{
    private static readonly SaveErrors<DiscountCode, DiscountCodeErrors.NotAvailable> AddErrors =
        new SaveErrors<DiscountCode, DiscountCodeErrors.NotAvailable>()
            .OnUniqueIndex(
                ReservationsDbContext.UniqueCodeIndex,
                discountCode => new DiscountCodeErrors.NotAvailable(discountCode.Code));

    public Task<DiscountCode?> GetAsync(DiscountCodeId discountCodeId, CancellationToken cancellationToken) =>
        // tracked: SaveAsync saves what changed
        db.DiscountCodes.SingleOrDefaultAsync(d => d.Id == discountCodeId, cancellationToken);

    public Task<DiscountCode?> FindByCodeAsync(string code, CancellationToken cancellationToken) =>
        db.DiscountCodes.SingleOrDefaultAsync(d => d.Code == code, cancellationToken);

    public async Task<Result<DiscountCodeErrors.NotAvailable>> AddAsync(
        DiscountCode discountCode,
        CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(discountCode.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(discountCode, AddErrors, cancellationToken);
    }

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        DiscountCode discountCode,
        CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(discountCode.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(discountCode, cancellationToken);
    }
}
