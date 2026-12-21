using Moderato.StronglyTypedValues;

namespace Reservations.Domain.Shared.Orders;

[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct OrderId(Guid Value);
