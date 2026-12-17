using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes.GetDiscountCode;
using Reservations.Domain.Shared.Orders;
using Microsoft.EntityFrameworkCore;

namespace Reservations.Infrastructure.Database.DiscountCodes;

/// <summary>Redeeming orders straight from <c>reservations.Orders</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class DiscountCodeRedemptionReadStore(ReservationsDbContext db) : IDiscountCodeRedemptionReadStore
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<DiscountCodeRedemption>> FindAsync(IReadOnlyCollection<OrderId> orderIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderIds);
        if (orderIds.Count == 0)
            return [];
        var ids = orderIds.ToList();
        return await db.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .OrderBy(o => o.PaidAt).ThenBy(o => o.Id)
            .Select(o => new DiscountCodeRedemption { OrderId = o.Id, PaidAt = o.PaidAt, TotalInCents = o.TotalInCents })
            .ToListAsync(cancellationToken);
    }
}
