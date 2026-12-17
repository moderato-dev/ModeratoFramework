using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Moderato.Results;

namespace Reservations.Application.DiscountCodes.GetDiscountCode;

/// <summary>GetDiscountCode: one of the tenant's discount codes with its usage, its status now and the orders that redeemed it.</summary>
/// <param name="discountCodes">The discount codes.</param>
/// <param name="redemptions">The redeeming orders.</param>
/// <param name="time">The clock (the status).</param>
public sealed class GetDiscountCodeHandler(IDiscountCodeRepository discountCodes, IDiscountCodeRedemptionReadStore redemptions, TimeProvider time)
{
    /// <summary>Reads the code.</summary>
    /// <param name="discountCodeId">The code.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The code, or not found (also another tenant's).</returns>
    public async Task<Result<DiscountCodeResponse, DiscountCodeNotFoundError>> HandleAsync(DiscountCodeId discountCodeId, CancellationToken cancellationToken)
    {
        var code = await discountCodes.GetAsync(discountCodeId, cancellationToken);
        if (code is null)
            return new DiscountCodeNotFoundError(discountCodeId);
        return new DiscountCodeResponse
        {
            DiscountCodeId = code.Id,
            Code = code.Code,
            Percentage = code.Percentage,
            ValidFrom = code.ValidFrom,
            ValidUntil = code.ValidUntil,
            MaxRedemptions = code.MaxRedemptions,
            Redemptions = code.RedemptionCount,
            RemainingRedemptions = code.RemainingRedemptions,
            PerformanceId = code.PerformanceId,
            Status = code.StatusAt(time.GetUtcNow()),
            RedeemedBy = await redemptions.FindAsync(code.Redemptions, cancellationToken),
        };
    }
}
