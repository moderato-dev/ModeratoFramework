using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Contracts;

/// <summary>The body of <c>QUERY /api/moderato/tenants</c>: the tenants, by name.</summary>
public sealed record TenantsQuery : PageRequest
{
    /// <summary>Part of the name or the slug.</summary>
    /// <example>acme</example>
    [MaxLength(StringLengths.Default)]
    public string? Search { get; init; }

    /// <summary>Only suspended tenants, or only active ones; empty: both.</summary>
    /// <example>false</example>
    public bool? IsSuspended { get; init; }
}

/// <summary>A tenant in a list.</summary>
public sealed record TenantListItem
{
    /// <summary>The ID; never changes.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required TenantId TenantId { get; init; }

    /// <summary>The readable name in URLs.</summary>
    /// <example>acme</example>
    public required TenantSlug Slug { get; init; }

    /// <summary>The display name.</summary>
    /// <example>Acme Corporation</example>
    public required string Name { get; init; }

    /// <summary>Whether the tenant is suspended: nobody gets in, the data is kept.</summary>
    /// <example>false</example>
    public required bool IsSuspended { get; init; }
}
