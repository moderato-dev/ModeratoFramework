using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Contracts.Responses;

/// <summary>A tenant.</summary>
public sealed record TenantResponse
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

    /// <summary>The slugs of before a rename that this tenant still holds, by slug.</summary>
    public required IReadOnlyList<FormerSlugItem> FormerSlugs { get; init; }

    /// <summary>The version: the <c>ETag</c>, and the <c>If-Match</c> of a rename.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}

/// <summary>A slug of before a rename: it redirects to the tenant until it is free or released.</summary>
public sealed record FormerSlugItem
{
    /// <summary>The former slug.</summary>
    /// <example>acme-old</example>
    public required TenantSlug Slug { get; init; }

    /// <summary>From when another tenant can claim it; empty: only after an administrator releases it.</summary>
    /// <example>2027-03-01T09:00:00+00:00</example>
    public DateTimeOffset? FreeFrom { get; init; }
}
