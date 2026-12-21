using Moderato.Results;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes;

/// <summary>DeactivateDiscountCode: no new orders can apply it; orders that hold it keep it. Idempotent.</summary>
/// <param name="discountCodes">The discount codes.</param>
public sealed class DeactivateDiscountCodeHandler(
    IDiscountCodeRepository discountCodes
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="discountCodeId">The code.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or not found / a conflict.</returns>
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
