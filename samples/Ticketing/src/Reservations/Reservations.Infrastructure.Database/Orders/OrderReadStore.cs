using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Orders;

namespace Reservations.Infrastructure.Database.Orders;

public sealed class OrderReadStore(
    ReservationsDbContext db
) : IOrderReadStore
{
    public Task<PagedResult<OrderListItem>> FindAsync(FindOrdersQuery query, CancellationToken cancellationToken)
    {
        return db.Orders.AsNoTracking()
            .WhereIf(query.PerformanceId is not null, o => o.PerformanceId == query.PerformanceId)
            .WhereIf(query.State is not null, o => o.State == query.State)
            .WhereIf(query.CustomerId is not null, o => o.CustomerId == query.CustomerId)
            .WhereIf(query.PlacedFrom is not null, o => o.PlacedAt >= query.PlacedFrom)
            .WhereIf(query.PlacedBefore is not null, o => o.PlacedAt < query.PlacedBefore)
            .OrderByDescending(o => o.PlacedAt).ThenBy(o => o.Id)
            .ToPagedResultAsync(query, OrderMappings.ToListItem, cancellationToken);
    }
}
