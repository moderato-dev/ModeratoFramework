using Microsoft.AspNetCore.Authorization;
using Moderato.Auditing.Abstractions;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed record RequestCheckoutCommand(OrderId OrderId, RequestCheckoutRequest Request);

public sealed class RequestCheckoutHandler(
    IOrderRepository orders,
    TimeProvider time,
    ICurrentUser user,
    IAuthorizationService authorization,
    IAuditScopeFactory audits
) : ICommandHandler<RequestCheckoutCommand, Result<RequestCheckoutError>>
{
    public async Task<Result<RequestCheckoutError>> HandleAsync(
        RequestCheckoutCommand command,
        CancellationToken cancellationToken)
    {
        var buyer = Buyer.Create(command.Request.BuyerEmail, command.Request.BuyerName);
        if (buyer.IsFailure)
            return buyer.Failure;

        var order = await orders.GetAsync(command.OrderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return new OrderErrors.NotFound(command.OrderId);

        var wasPending = order.State == OrderState.Pending;
        var requested = order.RequestCheckout(buyer.Value, time);
        if (requested.IsFailure)
            return requested.Failure;

        if (!wasPending)
            return Result.Ok();   // the same checkout again: nothing changed

        using var audit = audits.Begin("audit.orders.checkout-requested", ("orderId", order.Id.ToString()));

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
