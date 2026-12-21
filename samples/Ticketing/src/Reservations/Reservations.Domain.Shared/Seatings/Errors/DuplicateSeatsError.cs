using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>The request names a seat more than once.</summary>
/// <param name="Seats">The repeated seat labels, comma-separated.</param>
public sealed record DuplicateSeatsError(string Seats) : InvalidError("seatings.duplicate-seats");
