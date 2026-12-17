using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders.FindOrders;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Reservations.Infrastructure.Database.Orders;

/// <summary>Order lookups straight from <c>reservations.Orders</c> (tenant-filtered by the DbContext).</summary>
/// <param name="db">The module's DbContext.</param>
public sealed class OrderReadStore(ReservationsDbContext db) : IOrderReadStore
{
    /// <inheritdoc />
    public async Task<PagedResult<OrderListItem>> FindAsync(FindOrdersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var orders = db.Orders.AsNoTracking();
        if (query.PerformanceId is { } performanceId) orders = orders.Where(o => o.PerformanceId == performanceId);
        if (query.State is { } state) orders = orders.Where(o => o.State == state);
        if (query.CustomerId is { } customerId) orders = orders.Where(o => o.CustomerId == customerId);
        if (query.PlacedFrom is { } from) orders = orders.Where(o => o.PlacedAt >= from);
        if (query.PlacedBefore is { } before) orders = orders.Where(o => o.PlacedAt < before);

        var total = await orders.LongCountAsync(cancellationToken);
        var items = await orders
            .OrderByDescending(o => o.PlacedAt).ThenBy(o => o.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(o => new OrderListItem
            {
                OrderId = o.Id,
                PerformanceId = o.PerformanceId,
                CustomerId = o.CustomerId,
                State = o.State,
                Tickets = o.TicketCount,
                TotalInCents = o.TotalInCents,
                PlacedAt = o.PlacedAt,
                ExpiresAt = o.ExpiresAt,
            })
            .ToListAsync(cancellationToken);
        return PagedResult.Create(items, query, total);
    }
}
