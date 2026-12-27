using Moderato.Contracts;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;

namespace Reservations.Application.Orders;

public interface IOrderReadStore
{
    Task<PagedResult<OrderListItem>> FindAsync(FindOrdersQuery query, CancellationToken cancellationToken);
}
