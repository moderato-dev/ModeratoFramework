using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Moderato.Results;

namespace Reservations.Application.Orders.RequestCheckout;

/// <summary>RequestCheckout: the buyer's details at the edge, then the order fixes its amount and raises the checkout event (→ outbox → Payments).</summary>
/// <param name="orders">The orders.</param>
/// <param name="time">The clock.</param>
public sealed class RequestCheckoutHandler(IOrderRepository orders, TimeProvider time)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="access">Who asks.</param>
    /// <param name="request">The buyer.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why checkout was refused.</returns>
    public async Task<Result<RequestCheckoutError>> HandleAsync(OrderId orderId, OrderAccess access, RequestCheckoutRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(request);
        var buyer = Buyer.Create(request.BuyerEmail, request.BuyerName);
        if (buyer.IsFailure) return (RequestCheckoutError)buyer.Error;
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !access.CanAccess(order)) return (RequestCheckoutError)new OrderNotFoundError(orderId);
        var wasAwaitingPayment = order.State == OrderState.AwaitingPayment;
        var requested = order.RequestCheckout(buyer.Value, time);
        if (requested.IsFailure) return (RequestCheckoutError)requested.Error;
        if (wasAwaitingPayment) return Result.Ok();   // the same checkout again: nothing changed
        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure) return (RequestCheckoutError)saved.Error;
        return Result.Ok();
    }
}
