using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.EntityFrameworkCore;

/// <summary>
/// Stores a <see cref="TenantId"/> as its GUID.
/// </summary>
public sealed class TenantIdConverter : ValueConverter<TenantId, Guid>
{
    /// <summary>Creates the converter.</summary>
    public TenantIdConverter()
        : base(id => id.Value, value => TenantId.From(value))
    {
    }
}
