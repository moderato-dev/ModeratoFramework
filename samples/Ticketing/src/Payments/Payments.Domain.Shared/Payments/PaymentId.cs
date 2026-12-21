using Moderato.StronglyTypedValues;

namespace Payments.Domain.Shared.Payments;

[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct PaymentId(Guid Value);
