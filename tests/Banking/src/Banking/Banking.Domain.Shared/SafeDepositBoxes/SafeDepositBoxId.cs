using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.SafeDepositBoxes;

[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct SafeDepositBoxId(Guid Value);
