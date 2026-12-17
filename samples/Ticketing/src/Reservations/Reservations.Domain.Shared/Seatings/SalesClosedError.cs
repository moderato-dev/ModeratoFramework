using Moderato.Results;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>The performance takes no more holds.</summary>
/// <param name="Reason">Why.</param>
public sealed record SalesClosedError(SalesClosedReason Reason) : StateConflictError("seatings.sales-closed");
