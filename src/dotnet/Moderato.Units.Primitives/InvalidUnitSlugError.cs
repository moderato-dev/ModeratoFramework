using Moderato.Results;

namespace Moderato.Units.Primitives;

/// <summary>The value does not match <see cref="UnitSlug.Pattern"/>.</summary>
public sealed record InvalidUnitSlugError() : InvalidError("units.slug-invalid");
