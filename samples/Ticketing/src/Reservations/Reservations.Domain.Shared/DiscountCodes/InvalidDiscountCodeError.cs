using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>A new discount code is not valid (400 on the field).</summary>
/// <param name="Problem">What is wrong.</param>
public sealed record InvalidDiscountCodeError(DiscountCodeDefinitionProblem Problem) : DomainError("discount-codes.invalid");
