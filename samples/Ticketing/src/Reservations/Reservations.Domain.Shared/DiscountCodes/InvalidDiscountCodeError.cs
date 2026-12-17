using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>A new discount code is not valid.</summary>
/// <param name="Problem">What is wrong.</param>
public sealed record InvalidDiscountCodeError(DiscountCodeDefinitionProblem Problem) : InvalidError("discount-codes.invalid");
