using Moderato.Results;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>Why ApplyDiscountCode fails.</summary>
public union ApplyDiscountCodeError(
    OrderNotFoundError, UnknownDiscountCodeError, OrderNotPendingError, HoldExpiredError, DiscountCodeNotApplicableError, ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator ApplyDiscountCodeError(ApplyDiscountCodeRuleError error) => error switch
    {
        OrderNotPendingError e => e,
        HoldExpiredError e => e,
        DiscountCodeNotApplicableError e => e,
    };
}
