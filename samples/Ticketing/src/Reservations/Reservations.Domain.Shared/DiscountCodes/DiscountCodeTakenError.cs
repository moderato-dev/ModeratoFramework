using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>The tenant already has a discount code with this code.</summary>
/// <param name="EnteredCode">The code.</param>
public sealed record DiscountCodeTakenError(string EnteredCode) : StateConflictError("discount-codes.taken");
