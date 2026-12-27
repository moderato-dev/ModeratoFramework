using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

/// <summary>The configured tenants, section <see cref="SectionName"/>. Validated on start.</summary>
public sealed class MultiTenancyOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:MultiTenancy";

    /// <summary>The tenants; at least one, unique IDs and slugs.</summary>
    public IList<TenantOptions> Tenants { get; } = [];
}

/// <summary>One configured tenant.</summary>
public sealed class TenantOptions
{
    /// <summary>The tenant ID: a GUID (<see cref="TenantId"/>), made once and never changed.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The readable name in URLs, logs and tools (<see cref="TenantSlug.Pattern"/>).</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>The display name.</summary>
    public string Name { get; set; } = string.Empty;
}
