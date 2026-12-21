using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

public union RequestCheckoutError(
    OrderErrors.NotFound,
    OrderErrors.InvalidBuyer,
    OrderErrors.NotPending,
    OrderErrors.HoldExpired,
    ConcurrencyConflictError)
{
    public static implicit operator RequestCheckoutError(CheckoutRuleError error) => error switch
    {
        OrderErrors.NotPending e => e,
        OrderErrors.HoldExpired e => e,
    };
}
