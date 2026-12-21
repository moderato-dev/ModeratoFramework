using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

/// <summary>GetOrder: the order for its owner or the back office; for anyone else it does not exist.</summary>
/// <param name="orders">The orders.</param>
/// <param name="user">The current user.</param>
/// <param name="authorization">Decides with <see cref="OrderAuthorizationHandler"/>.</param>
public sealed class GetOrderHandler(
    IOrderRepository orders,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    /// <summary>Reads the order.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The order, or not found.</returns>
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
