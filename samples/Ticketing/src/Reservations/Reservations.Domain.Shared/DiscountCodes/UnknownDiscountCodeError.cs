using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>The code entered on an order does not exist (422: a reference in the body).</summary>
/// <param name="EnteredCode">The code entered.</param>
public sealed record UnknownDiscountCodeError(string EnteredCode) : DomainError("discount-codes.unknown");
