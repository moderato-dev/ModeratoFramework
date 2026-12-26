using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

/// <summary>
/// Stores a <see cref="UnitId"/> as its GUID.
/// </summary>
public sealed class UnitIdConverter : ValueConverter<UnitId, Guid>
{
    /// <summary>Creates the converter.</summary>
    public UnitIdConverter()
        : base(id => id.Value, value => UnitId.From(value))
    {
    }
}
