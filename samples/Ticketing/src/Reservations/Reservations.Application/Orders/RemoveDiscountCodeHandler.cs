using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

/// <summary>RemoveDiscountCode: the order drops its code (the group discount stays automatic).</summary>
/// <param name="orders">The orders.</param>
/// <param name="user">The current user.</param>
/// <param name="authorization">Decides with <see cref="OrderAuthorizationHandler"/>.</param>
public sealed class RemoveDiscountCodeHandler(
    IOrderRepository orders,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why the code stays.</returns>
    public async Task<Result<RemoveDiscountCodeError>> HandleAsync(OrderId orderId, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return (RemoveDiscountCodeError)new OrderErrors.NotFound(orderId);

        if (order.DiscountCode is null && order.State == OrderState.Pending)
            return Result.Ok();   // nothing to remove: no save

        var removed = order.RemoveDiscountCode();
        if (removed.IsFailure)
            return (RemoveDiscountCodeError)removed.Error;

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return (RemoveDiscountCodeError)saved.Error;

        return Result.Ok();
    }
}
