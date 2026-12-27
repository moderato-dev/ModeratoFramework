using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed record GetOrderQuery(OrderId OrderId) : IQuery<Result<OrderResponse, OrderErrors.NotFound>>;

public sealed class GetOrderHandler(
    IOrderRepository orders,
    ICurrentUser user,
    IAuthorizationService authorization
) : IQueryHandler<GetOrderQuery, Result<OrderResponse, OrderErrors.NotFound>>
{
    public async Task<Result<OrderResponse, OrderErrors.NotFound>> HandleAsync(
        GetOrderQuery query,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(query.OrderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Read))
            return new OrderErrors.NotFound(query.OrderId);

        return order.ToResponse();
    }
}
