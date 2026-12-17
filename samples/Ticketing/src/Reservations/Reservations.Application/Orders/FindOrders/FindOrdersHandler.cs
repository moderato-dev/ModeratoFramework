using Reservations.Application.Contracts.Orders;
using Moderato.Contracts;

namespace Reservations.Application.Orders.FindOrders;

/// <summary>FindOrders: a page of the tenant's orders for the back office.</summary>
/// <param name="readStore">The read store.</param>
public sealed class FindOrdersHandler(IOrderReadStore readStore)
{
    /// <summary>Reads a page.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public Task<PagedResult<OrderListItem>> HandleAsync(FindOrdersQuery query, CancellationToken cancellationToken) => readStore.FindAsync(query, cancellationToken);
}
