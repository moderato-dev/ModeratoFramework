using Moderato.StronglyTypedValues;

namespace Catalog.Domain.Shared.Halls;

/// <summary>
/// A hall's ID: a Guid in SQL Server order (the generator adds <c>New(TimeProvider)</c>), known before the insert (the
/// <c>Location</c> of the create and an idempotent replay need it).
/// </summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct HallId(Guid Value);
