using Moderato.Contracts;
using Reservations.Application.Contracts.Orders;

namespace Reservations.Application.Orders;

public interface IOrderReadStore
{
    Task<PagedResult<OrderListItem>> FindAsync(FindOrdersQuery query, CancellationToken cancellationToken);
}
