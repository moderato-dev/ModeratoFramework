using Moderato.StronglyTypedValues;

namespace Reservations.Domain.Shared.DiscountCodes;

[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct DiscountCodeId(Guid Value);
