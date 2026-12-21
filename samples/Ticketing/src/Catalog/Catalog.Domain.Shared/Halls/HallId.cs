using Moderato.StronglyTypedValues;

namespace Catalog.Domain.Shared.Halls;

[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct HallId(Guid Value);
