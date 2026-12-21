using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

/// <summary>The discount code does not apply to the order.</summary>
/// <param name="Reason">Why.</param>
public sealed record DiscountCodeNotApplicableError(DiscountCodeProblem Reason) : RuleViolationError("discount-codes.not-applicable");
