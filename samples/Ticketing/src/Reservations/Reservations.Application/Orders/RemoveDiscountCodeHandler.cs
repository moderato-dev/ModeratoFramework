using Microsoft.AspNetCore.Authorization;
using Moderato.Auditing.Abstractions;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed record RemoveDiscountCodeCommand(OrderId OrderId);

public sealed class RemoveDiscountCodeHandler(
    IOrderRepository orders,
    ICurrentUser user,
    IAuthorizationService authorization,
    IAuditScopeFactory audits
) : ICommandHandler<RemoveDiscountCodeCommand, Result<RemoveDiscountCodeError>>
{
    public async Task<Result<RemoveDiscountCodeError>> HandleAsync(
        RemoveDiscountCodeCommand command,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(command.OrderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return new OrderErrors.NotFound(command.OrderId);

        if (order.DiscountCode is null && order.State == OrderState.Pending)
            return Result.Ok();   // nothing to remove: no save

        var removed = order.RemoveDiscountCode();
        if (removed.IsFailure)
            return removed.Failure;

        using var audit = audits.Begin("audit.orders.discount-code-removed", ("orderId", order.Id.ToString()));

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
