using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>Seats held by another order or sold (422): nothing was held.</summary>
/// <param name="Seats">The unavailable seat labels, comma-separated.</param>
public sealed record SeatsUnavailableError(string Seats) : DomainError("seatings.seats-unavailable");
