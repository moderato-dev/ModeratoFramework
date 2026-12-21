using Moderato.StronglyTypedValues;

namespace Catalog.Domain.Shared.Performances;

/// <summary>
/// A performance's ID: a Guid in SQL Server order (the generator adds <c>New(TimeProvider)</c>), known before the
/// insert (the <c>Location</c> of the create, an idempotent replay and the events need it).
/// </summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct PerformanceId(Guid Value);
