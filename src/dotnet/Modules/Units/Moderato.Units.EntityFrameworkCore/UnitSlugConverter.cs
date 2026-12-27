using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore;

/// <summary>
/// Stores a <see cref="UnitSlug"/> as its text.
/// </summary>
public sealed class UnitSlugConverter : ValueConverter<UnitSlug, string>
{
    /// <summary>Creates the converter.</summary>
    public UnitSlugConverter()
        : base(slug => slug.Value, value => UnitSlug.From(value))
    {
    }
}
