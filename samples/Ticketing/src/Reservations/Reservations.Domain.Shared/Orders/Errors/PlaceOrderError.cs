using Moderato.Results;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>
/// Why PlaceOrder (hold seats → new order) fails: the seating's rules, and a concurrent hold of the same seating (409,
/// retry).
/// </summary>
public union PlaceOrderError(
    SeatingErrors.Unknown,
    SeatingErrors.SalesClosed,
    SeatingErrors.TooManySeats,
    SeatingErrors.DuplicateSeats,
    SeatingErrors.UnknownSeats,
    SeatingErrors.SeatsUnavailable,
    ConcurrencyConflictError)
{
    /// <summary>Widening: a new rule error fails the build here until it is added above.</summary>
    /// <param name="error">The rule error.</param>
    public static implicit operator PlaceOrderError(HoldSeatsRuleError error) => error switch
    {
        SeatingErrors.SalesClosed e => e,
        SeatingErrors.TooManySeats e => e,
        SeatingErrors.DuplicateSeats e => e,
        SeatingErrors.UnknownSeats e => e,
        SeatingErrors.SeatsUnavailable e => e,
    };
}
