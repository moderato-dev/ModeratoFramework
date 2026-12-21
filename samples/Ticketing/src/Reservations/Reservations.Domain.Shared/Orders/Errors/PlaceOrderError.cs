using Moderato.Results;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Domain.Shared.Orders.Errors;

public union PlaceOrderError(
    SeatingErrors.Unknown,
    SeatingErrors.SalesClosed,
    SeatingErrors.TooManySeats,
    SeatingErrors.DuplicateSeats,
    SeatingErrors.UnknownSeats,
    SeatingErrors.SeatsUnavailable,
    ConcurrencyConflictError)
{
    public static implicit operator PlaceOrderError(HoldSeatsRuleError error) => error switch
    {
        SeatingErrors.SalesClosed e => e,
        SeatingErrors.TooManySeats e => e,
        SeatingErrors.DuplicateSeats e => e,
        SeatingErrors.UnknownSeats e => e,
        SeatingErrors.SeatsUnavailable e => e,
    };
}
