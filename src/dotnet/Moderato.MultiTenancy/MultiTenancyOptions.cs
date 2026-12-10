using System.ComponentModel.DataAnnotations;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.MultiTenancy;

/// <summary>The configured tenants, section <see cref="SectionName"/>. Validated on start.</summary>
public sealed class MultiTenancyOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:MultiTenancy";

    /// <summary>The tenants; at least one, unique IDs.</summary>
    [MinLength(1)]
    public IList<TenantOptions> Tenants { get; } = [];
}

/// <summary>One configured tenant.</summary>
public sealed class TenantOptions
{
    /// <summary>The tenant ID (<see cref="TenantId.Pattern"/>).</summary>
    [Required]
    [RegularExpression(TenantId.Pattern)]
    public string Id { get; set; } = string.Empty;

    /// <summary>The display name.</summary>
    [Required]
    public string Name { get; set; } = string.Empty;
}
