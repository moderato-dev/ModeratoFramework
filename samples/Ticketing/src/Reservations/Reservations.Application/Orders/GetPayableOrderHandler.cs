using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed class GetPayableOrderHandler(
    IOrderRepository orders
) : IQueryHandler<GetPayableOrderQuery, Result<PayableOrder, OrderErrors.NotFound>>
{
    public async Task<Result<PayableOrder, OrderErrors.NotFound>> HandleAsync(
        GetPayableOrderQuery query,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(query.OrderId, cancellationToken);
        if (order is null)
            return new OrderErrors.NotFound(query.OrderId);

        return order.ToPayable();
    }
}
