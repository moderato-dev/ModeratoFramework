using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings.Errors;

/// <summary>An order names a performance whose tickets are not on sale (unknown, not on sale yet, or another tenant's).</summary>
/// <param name="PerformanceId">The performance named.</param>
public sealed record UnknownSeatingError(PerformanceId PerformanceId) : InvalidReferenceError("seatings.unknown");
