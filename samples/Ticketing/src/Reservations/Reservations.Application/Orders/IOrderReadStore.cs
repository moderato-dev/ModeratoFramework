using Moderato.Contracts;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

/// <summary>Order lookups for the back office (implemented in the database project).</summary>
public interface IOrderReadStore
{
    /// <summary>A page of orders, newest first, then ID.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    Task<PagedResult<OrderListItem>> FindAsync(FindOrdersQuery query, CancellationToken cancellationToken);
}
