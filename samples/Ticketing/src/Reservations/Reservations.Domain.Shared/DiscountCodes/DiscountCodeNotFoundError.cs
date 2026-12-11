using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>No such discount code for the caller (404).</summary>
/// <param name="DiscountCodeId">The discount code asked for.</param>
public sealed record DiscountCodeNotFoundError(DiscountCodeId DiscountCodeId) : DomainError("discount-codes.not-found");
