using Moderato.Results;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes;

public sealed class GetDiscountCodeHandler(
    IDiscountCodeRepository discountCodes,
    IDiscountCodeRedemptionReadStore redemptions,
    TimeProvider time
)
{
    public async Task<Result<DiscountCodeResponse, DiscountCodeErrors.NotFound>> HandleAsync(
        DiscountCodeId discountCodeId,
        CancellationToken cancellationToken)
    {
        var code = await discountCodes.GetAsync(discountCodeId, cancellationToken);
        if (code is null)
            return new DiscountCodeErrors.NotFound(discountCodeId);

        var redeemedBy = await redemptions.FindAsync(code.Redemptions, cancellationToken);

        return code.ToResponse(time.GetUtcNow(), redeemedBy);
    }
}
