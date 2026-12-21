using Moderato.Context;
using Moderato.Contracts;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public sealed class FindOrdersHandler(
    IOrderReadStore readStore,
    ICurrentUser user
)
{
    public Task<PagedResult<OrderListItem>> HandleAsync(FindOrdersQuery query, CancellationToken cancellationToken)
    {
        var allowed = OrderAuthorizationHandler.CanReadEveryOrder(user.Principal)
            ? query
            : query with { CustomerId = user.UserId };
        return readStore.FindAsync(allowed, cancellationToken);
    }
}
