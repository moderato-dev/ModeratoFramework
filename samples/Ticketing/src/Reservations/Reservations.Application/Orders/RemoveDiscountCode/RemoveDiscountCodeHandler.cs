using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Moderato.Results;

namespace Reservations.Application.Orders.RemoveDiscountCode;

/// <summary>RemoveDiscountCode: the order drops its code (the group discount stays automatic).</summary>
/// <param name="orders">The orders.</param>
public sealed class RemoveDiscountCodeHandler(IOrderRepository orders)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="access">Who asks.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why the code stays.</returns>
    public async Task<Result<RemoveDiscountCodeError>> HandleAsync(OrderId orderId, OrderAccess access, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !access.CanAccess(order)) return (RemoveDiscountCodeError)new OrderNotFoundError(orderId);
        if (order.DiscountCode is null && order.State == OrderState.Pending) return Result.Ok();   // nothing to remove: no save
        var removed = order.RemoveDiscountCode();
        if (removed.IsFailure) return (RemoveDiscountCodeError)removed.Error;
        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure) return (RemoveDiscountCodeError)saved.Error;
        return Result.Ok();
    }
}
