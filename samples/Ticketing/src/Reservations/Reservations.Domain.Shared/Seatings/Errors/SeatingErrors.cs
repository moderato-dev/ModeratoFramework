using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

public static partial class SeatingErrors
{
    public sealed record DuplicateSeats(string Seats) : InvalidError("seatings.duplicate-seats");
    public sealed record SalesClosed(SalesClosedReason Reason) : StateConflictError("seatings.sales-closed");
    public sealed record NotFound(PerformanceId PerformanceId) : NotFoundError("seatings.not-found");
    public sealed record SeatsUnavailable(string Seats) : StateConflictError("seatings.seats-unavailable");
    public sealed record TooManySeats(int Requested, int Maximum) : RuleViolationError("seatings.too-many-seats");
    public sealed record Unknown(PerformanceId PerformanceId) : InvalidReferenceError("seatings.unknown");
    public sealed record UnknownSeats(string Seats) : InvalidReferenceError("seatings.unknown-seats");
}
