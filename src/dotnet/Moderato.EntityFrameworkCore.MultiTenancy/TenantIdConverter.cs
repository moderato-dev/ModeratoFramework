using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy;

/// <summary>
/// Stores a <see cref="TenantId"/> as its value; reading trusts the stored value (<c>TenantId.From</c>, no validation).
/// </summary>
public sealed class TenantIdConverter : ValueConverter<TenantId, string>
{
    /// <summary>Creates the converter.</summary>
    public TenantIdConverter()
        : base(id => id.Value, value => TenantId.From(value))
    {
    }
}
