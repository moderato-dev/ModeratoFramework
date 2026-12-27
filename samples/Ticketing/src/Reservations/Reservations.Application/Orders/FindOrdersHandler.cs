using Moderato.Context;
using Moderato.Contracts;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Seatings;

namespace Reservations.Application.Orders;

public sealed class FindOrdersHandler(
    IOrderReadStore readStore,
    CatalogTitles catalogTitles,
    ICurrentUser user
) : IQueryHandler<FindOrdersQuery, PagedResult<OrderListItem>>
{
    public async Task<PagedResult<OrderListItem>> HandleAsync(
        FindOrdersQuery query,
        CancellationToken cancellationToken)
    {
        var allowed = OrderAuthorizationHandler.CanReadEveryOrder(user.Principal)
            ? query
            : query with { CustomerId = user.UserId };
        var page = await readStore.FindAsync(allowed, cancellationToken);
        var titles = await catalogTitles.GetAsync(page.Items.Select(o => o.PerformanceId), cancellationToken);
        return page.WithTitles(titles);
    }
}
