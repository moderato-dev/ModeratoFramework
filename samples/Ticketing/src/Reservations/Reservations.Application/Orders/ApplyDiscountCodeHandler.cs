using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed class ApplyDiscountCodeHandler(
    IOrderRepository orders,
    IDiscountCodeRepository discountCodes,
    TimeProvider time,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    public async Task<Result<ApplyDiscountCodeError>> HandleAsync(
        OrderId orderId,
        ApplyDiscountCodeRequest request,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !await authorization.CanAsync(user.Principal, order, OrderOperations.Change))
            return (ApplyDiscountCodeError)new OrderErrors.NotFound(orderId);

        var discountCode = await discountCodes.FindByCodeAsync(
            request.Code.Trim().ToUpperInvariant(),
            cancellationToken);
        if (discountCode is null)
            return (ApplyDiscountCodeError)new DiscountCodeErrors.Unknown(request.Code);

        var applied = order.ApplyDiscountCode(discountCode, time);
        if (applied.IsFailure)
            return (ApplyDiscountCodeError)applied.Error;

        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure)
            return (ApplyDiscountCodeError)saved.Error;

        return Result.Ok();
    }
}
