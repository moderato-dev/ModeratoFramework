using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.Transfers;

[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct TransferId(Guid Value);
