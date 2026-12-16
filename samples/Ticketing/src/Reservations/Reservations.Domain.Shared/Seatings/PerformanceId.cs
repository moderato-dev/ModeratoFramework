using Moderato.Ids;

namespace Reservations.Domain.Shared.Seatings;

/// <summary>
/// A performance as Reservations sells it: the same Guid as Catalog's performance (the put-on-sale event carries it). The
/// seating of a performance is keyed by it: one seating per performance, and a redelivered put-on-sale event finds it.
/// </summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct PerformanceId(Guid Value);
