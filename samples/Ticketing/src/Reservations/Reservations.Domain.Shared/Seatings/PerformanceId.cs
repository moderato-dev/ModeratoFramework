using Moderato.StronglyTypedValues;

namespace Reservations.Domain.Shared.Seatings;

[StronglyTypedId(Owner = "catalog")]
public readonly partial record struct PerformanceId(Guid Value);
