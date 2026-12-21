using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed class RequestCheckoutHandler(
    IOrderRepository orders,
    TimeProvider time,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    public async Task<Result<RequestCheckoutError>> HandleAsync(
        OrderId orderId,
        RequestCheckoutRequest request,
        CancellationToken cancellationToken)
    {
        var buyer = Buyer.Create(request.BuyerEmail, request.BuyerName);
        if (buyer.IsFailure)
            return (RequestCheckoutError)buyer.Error;

        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return (RequestCheckoutError)new OrderErrors.NotFound(orderId);

        var wasAwaitingPayment = order.State == OrderState.AwaitingPayment;
        var requested = order.RequestCheckout(buyer.Value, time);
        if (requested.IsFailure)
            return (RequestCheckoutError)requested.Error;

        if (wasAwaitingPayment)
            return Result.Ok();   // the same checkout again: nothing changed

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return (RequestCheckoutError)saved.Error;

        return Result.Ok();
    }
}
