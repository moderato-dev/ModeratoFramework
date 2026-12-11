using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Moderato.Results;

namespace Reservations.Application.Orders.CancelOrder;

/// <summary>CancelOrder: by its owner (<see cref="CancellationReason.ByCustomer"/>) or the back office; the seats are released from the event.</summary>
/// <param name="orders">The orders.</param>
/// <param name="time">The clock.</param>
public sealed class CancelOrderHandler(IOrderRepository orders, TimeProvider time)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="access">Who asks.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why it cannot be cancelled.</returns>
    public async Task<Result<CancelOrderError>> HandleAsync(OrderId orderId, OrderAccess access, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !access.CanAccess(order)) return (CancelOrderError)new OrderNotFoundError(orderId);
        if (order.State == OrderState.Cancelled) return Result.Ok();   // already: nothing changes
        var isOwner = string.Equals(order.CustomerId, access.UserId, StringComparison.Ordinal);
        var cancelled = order.Cancel(isOwner ? CancellationReason.ByCustomer : CancellationReason.ByBackOffice, time);
        if (cancelled.IsFailure) return (CancelOrderError)cancelled.Error;
        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure) return (CancelOrderError)saved.Error;
        return Result.Ok();
    }
}
