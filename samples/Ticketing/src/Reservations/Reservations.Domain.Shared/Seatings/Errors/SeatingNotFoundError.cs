using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>No tickets are on sale for this performance (unknown, not on sale yet, or another tenant's): 404 on its seat map, 422 in an order.</summary>
/// <param name="PerformanceId">The performance asked for.</param>
public sealed record SeatingNotFoundError(PerformanceId PerformanceId) : NotFoundError("seatings.not-found");
