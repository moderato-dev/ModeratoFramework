using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>The errors of a seating.</summary>
public static partial class SeatingErrors
{
    /// <summary>The request names a seat more than once.</summary>
    /// <param name="Seats">The repeated seat labels, comma-separated.</param>
    public sealed record DuplicateSeats(string Seats) : InvalidError("seatings.duplicate-seats");

    /// <summary>The performance takes no more holds.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record SalesClosed(SalesClosedReason Reason) : StateConflictError("seatings.sales-closed");

    /// <summary>
    /// No tickets are on sale for this performance (unknown, not on sale yet, or another tenant's): 404 on its seat
    /// map, 422 in an order.
    /// </summary>
    /// <param name="PerformanceId">The performance asked for.</param>
    public sealed record NotFound(PerformanceId PerformanceId) : NotFoundError("seatings.not-found");

    /// <summary>Seats held by another order or sold: nothing was held.</summary>
    /// <param name="Seats">The unavailable seat labels, comma-separated.</param>
    public sealed record SeatsUnavailable(string Seats) : StateConflictError("seatings.seats-unavailable");

    /// <summary>An order holds at most <see cref="SeatingConstants.MaxSeatsPerOrder"/> seats.</summary>
    /// <param name="Requested">The seats asked for.</param>
    /// <param name="Maximum">The maximum.</param>
    public sealed record TooManySeats(int Requested, int Maximum) : RuleViolationError("seatings.too-many-seats");

    /// <summary>
    /// An order names a performance whose tickets are not on sale (unknown, not on sale yet, or another tenant's).
    /// </summary>
    /// <param name="PerformanceId">The performance named.</param>
    public sealed record Unknown(PerformanceId PerformanceId) : InvalidReferenceError("seatings.unknown");

    /// <summary>Seats the hall does not have.</summary>
    /// <param name="Seats">The unknown seat labels, comma-separated.</param>
    public sealed record UnknownSeats(string Seats) : InvalidReferenceError("seatings.unknown-seats");
}
