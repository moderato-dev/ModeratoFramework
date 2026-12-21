using Moderato.Results;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes;

public sealed class DeactivateDiscountCodeHandler(
    IDiscountCodeRepository discountCodes
)
{
    public async Task<Result<DeactivateDiscountCodeError>> HandleAsync(
        DiscountCodeId discountCodeId,
        CancellationToken cancellationToken)
    {
        var discountCode = await discountCodes.GetAsync(discountCodeId, cancellationToken);
        if (discountCode is null)
            return (DeactivateDiscountCodeError)new DiscountCodeErrors.NotFound(discountCodeId);

        if (!discountCode.IsActive)
            return Result.Ok();

        discountCode.Deactivate();
        var saved = await discountCodes.SaveAsync(discountCode, cancellationToken);
        if (saved.IsFailure)
            return (DeactivateDiscountCodeError)saved.Error;

        return Result.Ok();
    }
}
