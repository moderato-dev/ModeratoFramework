using Moderato.Results;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

/// <summary>Reservations' implementation of <see cref="IPayableOrders"/> for Payments: read-only.</summary>
/// <param name="orders">The orders.</param>
public sealed class PayableOrders(
    IOrderRepository orders
) : IPayableOrders
{
    /// <inheritdoc />
    public async Task<Result<PayableOrder, OrderErrors.NotFound>> GetAsync(
        OrderId orderId,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null)
            return new OrderErrors.NotFound(orderId);

        return new PayableOrder(
            order.Id,
            order.TotalInCents,
            OrderConstants.Currency,
            order.State,
            order.ExpiresAt,
            order.CustomerId);
    }
}
