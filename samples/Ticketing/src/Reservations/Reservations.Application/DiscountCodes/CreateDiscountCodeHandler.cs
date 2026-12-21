using Moderato.Results;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes;

/// <summary>
/// CreateDiscountCode: the code is checked at the edge and must be the tenant's only one with that code. Two creates of
/// the same code at once: the unique index refuses the second (a 500, documented race; the idempotency key covers
/// client retries).
/// </summary>
/// <param name="discountCodes">The discount codes.</param>
/// <param name="time">The clock.</param>
public sealed class CreateDiscountCodeHandler(
    IDiscountCodeRepository discountCodes,
    TimeProvider time
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The new code, or why it was refused.</returns>
    public async Task<Result<CreateDiscountCodeResponse, CreateDiscountCodeError>> HandleAsync(
        CreateDiscountCodeRequest request,
        CancellationToken cancellationToken)
    {
        var created = DiscountCode.Create(
            request.Code,
            request.Percentage,
            request.ValidFrom,
            request.ValidUntil,
            request.MaxRedemptions,
            request.PerformanceId,
            time);
        if (created.IsFailure)
            return (CreateDiscountCodeError)created.Error;

        if (await discountCodes.FindByCodeAsync(created.Value.Code, cancellationToken) is not null)
            return (CreateDiscountCodeError)new DiscountCodeErrors.NotAvailable(created.Value.Code);

        var saved = await discountCodes.SaveAsync(created.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new discount code cannot conflict: its ID is new.")
            : new CreateDiscountCodeResponse { DiscountCodeId = created.Value.Id, Code = created.Value.Code };
    }
}
