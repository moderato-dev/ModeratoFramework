using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Contracts.Requests;

/// <summary>Changes the name and the slug of a tenant (<c>PUT</c> with <c>If-Match</c>).</summary>
public sealed record RenameTenantRequest
{
    /// <summary>The slug; what happens to the former one is the app's choice.</summary>
    /// <example>acme-europe</example>
    public required TenantSlug Slug { get; init; }

    /// <summary>The display name.</summary>
    /// <example>Acme Europe</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }
}
