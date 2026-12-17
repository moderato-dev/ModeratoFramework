using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Moderato.Results;

namespace Reservations.Application.Orders.GetOrder;

/// <summary>GetOrder: the order for its owner or the back office; for anyone else it does not exist.</summary>
/// <param name="orders">The orders.</param>
public sealed class GetOrderHandler(IOrderRepository orders)
{
    /// <summary>Reads the order.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="access">Who asks.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The order, or not found.</returns>
    public async Task<Result<OrderResponse, OrderNotFoundError>> HandleAsync(OrderId orderId, OrderAccess access, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !access.CanAccess(order)) return new OrderNotFoundError(orderId);
        return OrderMapping.ToResponse(order);
    }
}
