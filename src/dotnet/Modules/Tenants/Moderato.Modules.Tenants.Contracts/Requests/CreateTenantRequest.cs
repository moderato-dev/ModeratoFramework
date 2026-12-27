using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Contracts.Requests;

/// <summary>Creates a tenant: the body of <c>POST /api/moderato/tenants</c>.</summary>
public sealed record CreateTenantRequest
{
    /// <summary>The readable name in URLs; unique.</summary>
    /// <example>acme</example>
    public required TenantSlug Slug { get; init; }

    /// <summary>The display name.</summary>
    /// <example>Acme Corporation</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }

    /// <summary>The first tenant admin: the first sign-in with this address, verified by the identity provider, gets
    /// the role. Needs the identity module with roles managed in the app.</summary>
    /// <example>ada@acme.example</example>
    [MaxLength(StringLengths.Default)]
    public string? FirstAdminEmail { get; init; }
}
