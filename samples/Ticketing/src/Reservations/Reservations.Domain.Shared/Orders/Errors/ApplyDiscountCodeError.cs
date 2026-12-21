using Moderato.Results;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>Why ApplyDiscountCode fails.</summary>
public union ApplyDiscountCodeError(
    OrderErrors.NotFound,
    DiscountCodeErrors.Unknown,
    OrderErrors.NotPending,
    OrderErrors.HoldExpired,
    DiscountCodeErrors.NotApplicable,
    ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator ApplyDiscountCodeError(ApplyDiscountCodeRuleError error) => error switch
    {
        OrderErrors.NotPending e => e,
        OrderErrors.HoldExpired e => e,
        DiscountCodeErrors.NotApplicable e => e,
    };
}
