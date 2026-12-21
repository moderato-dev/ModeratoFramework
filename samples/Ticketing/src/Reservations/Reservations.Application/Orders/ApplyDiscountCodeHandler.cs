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

/// <summary>
/// ApplyDiscountCode: the order checks the code (read, passed in) and keeps it; the best single discount wins.
/// </summary>
/// <param name="orders">The orders.</param>
/// <param name="discountCodes">The discount codes.</param>
/// <param name="time">The clock.</param>
/// <param name="user">The current user.</param>
/// <param name="authorization">Decides with <see cref="OrderAuthorizationHandler"/>.</param>
public sealed class ApplyDiscountCodeHandler(
    IOrderRepository orders,
    IDiscountCodeRepository discountCodes,
    TimeProvider time,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="request">The code.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why the code was not applied.</returns>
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
