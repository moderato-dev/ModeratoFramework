using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>Seats the hall does not have (422).</summary>
/// <param name="Seats">The unknown seat labels, comma-separated.</param>
public sealed record UnknownSeatsError(string Seats) : DomainError("seatings.unknown-seats");
