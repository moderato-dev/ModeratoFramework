using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>Seats the hall does not have.</summary>
/// <param name="Seats">The unknown seat labels, comma-separated.</param>
public sealed record UnknownSeatsError(string Seats) : InvalidReferenceError("seatings.unknown-seats");
