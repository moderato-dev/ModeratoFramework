using Moderato.StronglyTypedValues;

namespace Catalog.Domain.Shared.Performances;

[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct PerformanceId(Guid Value);
