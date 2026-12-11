using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>The request names a seat more than once (400 on Seats).</summary>
/// <param name="Seats">The repeated seat labels, comma-separated.</param>
public sealed record DuplicateSeatsError(string Seats) : DomainError("seatings.duplicate-seats");
