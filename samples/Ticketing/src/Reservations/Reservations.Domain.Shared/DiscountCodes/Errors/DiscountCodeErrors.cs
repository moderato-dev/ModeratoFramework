using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

public static partial class DiscountCodeErrors
{
    public sealed record NotApplicable(DiscountCodeProblem Reason) : RuleViolationError(
        "discount-codes.not-applicable");

    public sealed record NotAvailable(string EnteredCode) : StateConflictError("discount-codes.not-available");
    public sealed record NotFound(DiscountCodeId DiscountCodeId) : NotFoundError("discount-codes.not-found");
    public sealed record Invalid(DiscountCodeDefinitionProblem Problem) : InvalidError("discount-codes.invalid");
    public sealed record Unknown(string EnteredCode) : InvalidReferenceError("discount-codes.unknown");
}
