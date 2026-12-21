using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

/// <summary>The code entered on an order does not exist.</summary>
/// <param name="EnteredCode">The code entered.</param>
public sealed record UnknownDiscountCodeError(string EnteredCode) : InvalidReferenceError("discount-codes.unknown");
