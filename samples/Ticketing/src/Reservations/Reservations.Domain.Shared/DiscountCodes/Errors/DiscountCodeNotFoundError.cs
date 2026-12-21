using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

/// <summary>No such discount code for the caller.</summary>
/// <param name="DiscountCodeId">The discount code asked for.</param>
public sealed record DiscountCodeNotFoundError(DiscountCodeId DiscountCodeId) : NotFoundError("discount-codes.not-found");
