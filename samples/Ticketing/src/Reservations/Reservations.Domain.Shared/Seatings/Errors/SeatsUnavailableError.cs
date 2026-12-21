using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>Seats held by another order or sold: nothing was held.</summary>
/// <param name="Seats">The unavailable seat labels, comma-separated.</param>
public sealed record SeatsUnavailableError(string Seats) : StateConflictError("seatings.seats-unavailable");
