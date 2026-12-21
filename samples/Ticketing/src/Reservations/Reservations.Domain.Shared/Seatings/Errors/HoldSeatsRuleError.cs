namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>The rules of holding seats: all or nothing.</summary>
public union HoldSeatsRuleError(
    SeatingErrors.SalesClosed,
    SeatingErrors.TooManySeats,
    SeatingErrors.DuplicateSeats,
    SeatingErrors.UnknownSeats,
    SeatingErrors.SeatsUnavailable);
