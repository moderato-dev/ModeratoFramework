using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

/// <summary>
/// CancelOrder: by its owner (<see cref="CancellationReason.ByCustomer"/>) or the back office; the seats are released
/// from the event.
/// </summary>
/// <param name="orders">The orders.</param>
/// <param name="time">The clock.</param>
/// <param name="user">The current user.</param>
/// <param name="authorization">Decides with <see cref="OrderAuthorizationHandler"/>.</param>
public sealed class CancelOrderHandler(
    IOrderRepository orders,
    TimeProvider time,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why it cannot be cancelled.</returns>
    public async Task<Result<CancelOrderError>> HandleAsync(OrderId orderId, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return (CancelOrderError)new OrderErrors.NotFound(orderId);

        if (order.State == OrderState.Cancelled)
            return Result.Ok();   // already: nothing changes

        var isOwner = string.Equals(order.CustomerId, user.UserId, StringComparison.Ordinal);
        var cancelled = order.Cancel(isOwner ? CancellationReason.ByCustomer : CancellationReason.ByBackOffice, time);
        if (cancelled.IsFailure)
            return (CancelOrderError)cancelled.Error;

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return (CancelOrderError)saved.Error;

        return Result.Ok();
    }
}
