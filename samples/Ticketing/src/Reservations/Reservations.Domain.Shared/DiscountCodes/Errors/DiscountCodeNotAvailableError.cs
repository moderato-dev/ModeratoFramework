using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

/// <summary>The code is not available: the tenant already has a discount code with it.</summary>
/// <param name="EnteredCode">The code.</param>
public sealed record DiscountCodeNotAvailableError(string EnteredCode) : StateConflictError("discount-codes.not-available");
