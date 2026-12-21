using Moderato.StronglyTypedValues;

namespace Payments.Domain.Shared.Payments;

[StronglyTypedId(Owner = "reservations")]
public readonly partial record struct OrderId(Guid Value);
