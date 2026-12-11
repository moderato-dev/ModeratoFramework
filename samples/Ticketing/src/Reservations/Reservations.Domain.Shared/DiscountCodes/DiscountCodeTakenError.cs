using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>The tenant already has a discount code with this code (422).</summary>
/// <param name="EnteredCode">The code.</param>
public sealed record DiscountCodeTakenError(string EnteredCode) : DomainError("discount-codes.taken");
