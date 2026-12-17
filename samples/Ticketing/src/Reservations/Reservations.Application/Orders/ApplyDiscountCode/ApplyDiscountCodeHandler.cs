using Reservations.Application.Contracts.Orders;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Moderato.Results;

namespace Reservations.Application.Orders.ApplyDiscountCode;

/// <summary>ApplyDiscountCode: the order checks the code (read, passed in) and keeps it; the best single discount wins.</summary>
/// <param name="orders">The orders.</param>
/// <param name="discountCodes">The discount codes.</param>
/// <param name="time">The clock.</param>
public sealed class ApplyDiscountCodeHandler(IOrderRepository orders, IDiscountCodeRepository discountCodes, TimeProvider time)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="access">Who asks.</param>
    /// <param name="request">The code.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why the code was not applied.</returns>
    public async Task<Result<ApplyDiscountCodeError>> HandleAsync(OrderId orderId, OrderAccess access, ApplyDiscountCodeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(request);
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || !access.CanAccess(order)) return (ApplyDiscountCodeError)new OrderNotFoundError(orderId);
        var discountCode = await discountCodes.FindByCodeAsync(request.Code.Trim().ToUpperInvariant(), cancellationToken);
        if (discountCode is null) return (ApplyDiscountCodeError)new UnknownDiscountCodeError(request.Code);
        var applied = order.ApplyDiscountCode(discountCode, time);
        if (applied.IsFailure) return (ApplyDiscountCodeError)applied.Error;
        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure) return (ApplyDiscountCodeError)saved.Error;
        return Result.Ok();
    }
}
