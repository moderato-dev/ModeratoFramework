using Moderato.StronglyTypedValues;

namespace Moderato.Units.Primitives;

/// <summary>Identifies a unit for its whole life, unique over all unit types: a time-ordered GUID
/// (<c>New(TimeProvider)</c>). Rows, links and messages hold it, never the name of the unit (ADR-0065).</summary>
/// <param name="Value">The GUID.</param>
[StronglyTypedId(GuidKind.V7)]
public readonly partial record struct UnitId(Guid Value);
