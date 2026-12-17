using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy;

/// <summary>Stores a <see cref="TenantId"/> as its value; reading validates it again (<see cref="TenantId.Pattern"/>).</summary>
public sealed class TenantIdConverter : ValueConverter<TenantId, string>
{
    /// <summary>Creates the converter.</summary>
    public TenantIdConverter()
        : base(id => id.Value, value => TenantId.Parse(value, null))
    {
    }
}
