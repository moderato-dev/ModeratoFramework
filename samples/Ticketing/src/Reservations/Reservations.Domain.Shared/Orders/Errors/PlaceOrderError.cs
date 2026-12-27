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
    ConcurrencyConflictError);
