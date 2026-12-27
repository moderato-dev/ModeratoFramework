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

public sealed record CancelOrderCommand(OrderId OrderId);

public sealed class CancelOrderHandler(
    IOrderRepository orders,
    TimeProvider time,
    ICurrentUser user,
    IAuthorizationService authorization,
    IAuditScopeFactory audits
) : ICommandHandler<CancelOrderCommand, Result<CancelOrderError>>
{
    public async Task<Result<CancelOrderError>> HandleAsync(
        CancelOrderCommand command,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(command.OrderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return new OrderErrors.NotFound(command.OrderId);

        if (order.State == OrderState.Cancelled)
            return Result.Ok();   // already: nothing changes

        var isOwner = string.Equals(order.CustomerId, user.UserId, StringComparison.Ordinal);
        var cancelled = order.Cancel(isOwner ? CancellationReason.ByCustomer : CancellationReason.ByBackOffice, time);
        if (cancelled.IsFailure)
            return cancelled.Failure;

        using var audit = audits.Begin("audit.orders.cancelled", ("orderId", order.Id.ToString()));

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
