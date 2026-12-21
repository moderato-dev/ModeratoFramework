using Moderato.Results;

namespace Reservations.Domain.Shared.DiscountCodes.Errors;

/// <summary>The errors of a discount code.</summary>
public static partial class DiscountCodeErrors
{
    /// <summary>The discount code does not apply to the order.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record NotApplicable(DiscountCodeProblem Reason) : RuleViolationError(
        "discount-codes.not-applicable");

    /// <summary>The code is not available: the tenant already has a discount code with it.</summary>
    /// <param name="EnteredCode">The code.</param>
    public sealed record NotAvailable(string EnteredCode) : StateConflictError("discount-codes.not-available");

    /// <summary>No such discount code for the caller.</summary>
    /// <param name="DiscountCodeId">The discount code asked for.</param>
    public sealed record NotFound(DiscountCodeId DiscountCodeId) : NotFoundError("discount-codes.not-found");

    /// <summary>A new discount code is not valid.</summary>
    /// <param name="Problem">What is wrong.</param>
    public sealed record Invalid(DiscountCodeDefinitionProblem Problem) : InvalidError("discount-codes.invalid");

    /// <summary>The code entered on an order does not exist.</summary>
    /// <param name="EnteredCode">The code entered.</param>
    public sealed record Unknown(string EnteredCode) : InvalidReferenceError("discount-codes.unknown");
}
