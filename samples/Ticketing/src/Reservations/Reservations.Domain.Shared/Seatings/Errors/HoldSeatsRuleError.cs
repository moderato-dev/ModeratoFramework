namespace Reservations.Domain.Shared.Seatings.Errors;

public union HoldSeatsRuleError(
    SeatingErrors.SalesClosed,
    SeatingErrors.TooManySeats,
    SeatingErrors.DuplicateSeats,
    SeatingErrors.UnknownSeats,
    SeatingErrors.SeatsUnavailable);
