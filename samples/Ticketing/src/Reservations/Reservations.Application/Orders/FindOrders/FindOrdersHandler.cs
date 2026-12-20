using Reservations.Application.Contracts.Orders;
using Moderato.Context;
using Moderato.Contracts;

namespace Reservations.Application.Orders.FindOrders;

/// <summary>FindOrders: a page of the tenant's orders for the back office and readers; a customer finds only their own.</summary>
/// <param name="readStore">The read store.</param>
/// <param name="user">The current user.</param>
public sealed class FindOrdersHandler(
    IOrderReadStore readStore,
    ICurrentUser user)
{
    /// <summary>Reads a page.</summary>
    /// <param name="query">Filters and paging; the customer filter is the caller's own unless they see every order.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public Task<PagedResult<OrderListItem>> HandleAsync(FindOrdersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var allowed = OrderAuthorizationHandler.CanReadEveryOrder(user.Principal) ? query : query with { CustomerId = user.UserId };
        return readStore.FindAsync(allowed, cancellationToken);
    }
}
