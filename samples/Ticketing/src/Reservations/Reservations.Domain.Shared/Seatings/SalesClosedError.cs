using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>The performance takes no more holds (422).</summary>
/// <param name="Reason">Why.</param>
public sealed record SalesClosedError(SalesClosedReason Reason) : DomainError("seatings.sales-closed");
