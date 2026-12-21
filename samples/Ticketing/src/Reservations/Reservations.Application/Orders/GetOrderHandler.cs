using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed class GetOrderHandler(
    IOrderRepository orders,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    public async Task<Result<OrderResponse, OrderErrors.NotFound>> HandleAsync(
        OrderId orderId,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Read))
            return new OrderErrors.NotFound(orderId);

        return order.ToResponse();
    }
}
