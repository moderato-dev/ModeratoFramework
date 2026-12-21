using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>Why RequestCheckout fails.</summary>
public union RequestCheckoutError(
    OrderErrors.NotFound,
    OrderErrors.InvalidBuyer,
    OrderErrors.NotPending,
    OrderErrors.HoldExpired,
    ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator RequestCheckoutError(CheckoutRuleError error) => error switch
    {
        OrderErrors.NotPending e => e,
        OrderErrors.HoldExpired e => e,
    };
}
