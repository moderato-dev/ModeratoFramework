using Microsoft.AspNetCore.Authorization;
using Moderato.Auditing.Abstractions;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed record ApplyDiscountCodeCommand(OrderId OrderId, ApplyDiscountCodeRequest Request);

public sealed class ApplyDiscountCodeHandler(
    IOrderRepository orders,
    IDiscountCodeRepository discountCodes,
    TimeProvider time,
    ICurrentUser user,
    IAuthorizationService authorization,
    IAuditScopeFactory audits
) : ICommandHandler<ApplyDiscountCodeCommand, Result<ApplyDiscountCodeError>>
{
    public async Task<Result<ApplyDiscountCodeError>> HandleAsync(
        ApplyDiscountCodeCommand command,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(command.OrderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return new OrderErrors.NotFound(command.OrderId);

        var discountCode = await discountCodes.FindByCodeAsync(
            command.Request.Code.Trim().ToUpperInvariant(),
            cancellationToken);
        if (discountCode is null)
            return new DiscountCodeErrors.Unknown(command.Request.Code);

        var applied = order.ApplyDiscountCode(discountCode, time);
        if (applied.IsFailure)
            return applied.Failure;

        using var audit = audits.Begin("audit.orders.discount-code-applied", ("code", discountCode.Code));

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
