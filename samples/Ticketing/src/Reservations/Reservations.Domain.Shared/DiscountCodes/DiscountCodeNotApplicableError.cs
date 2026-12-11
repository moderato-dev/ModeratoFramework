using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>The discount code does not apply to the order (422).</summary>
/// <param name="Reason">Why.</param>
public sealed record DiscountCodeNotApplicableError(DiscountCodeProblem Reason) : DomainError("discount-codes.not-applicable");
