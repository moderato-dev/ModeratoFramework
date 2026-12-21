using Microsoft.EntityFrameworkCore;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Infrastructure.Database.DiscountCodes;

public sealed class DiscountCodeRedemptionReadStore(
    ReservationsDbContext db
) : IDiscountCodeRedemptionReadStore
{
    public async Task<IReadOnlyList<DiscountCodeRedemption>> FindAsync(
        IReadOnlyCollection<OrderId> orderIds,
        CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0)
            return [];

        var ids = orderIds.ToList();
        return await db.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .OrderBy(o => o.PaidAt).ThenBy(o => o.Id)
            .Select(
                o => new DiscountCodeRedemption { OrderId = o.Id, PaidAt = o.PaidAt, TotalInCents = o.TotalInCents })
            .ToListAsync(cancellationToken);
    }
}
