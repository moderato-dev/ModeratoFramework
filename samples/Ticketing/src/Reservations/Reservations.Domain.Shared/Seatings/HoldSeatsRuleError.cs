namespace Reservations.Domain.Shared.Seatings;

/// <summary>The rules of holding seats: all or nothing.</summary>
public union HoldSeatsRuleError(SalesClosedError, TooManySeatsError, DuplicateSeatsError, UnknownSeatsError, SeatsUnavailableError);
