using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Tenants.Contracts;

/// <summary>The profile of the own tenant: what its admins keep up to date.</summary>
public sealed record TenantProfileResponse
{
    /// <summary>The display name. The slug in the address stays as it is.</summary>
    /// <example>Acme Corporation</example>
    public required string Name { get; init; }

    /// <summary>Who to contact at the tenant; none when not given.</summary>
    /// <example>Jo Peeters</example>
    public string? ContactName { get; init; }

    /// <summary>The address to contact the tenant on; none when not given.</summary>
    /// <example>jo@acme.example</example>
    public string? ContactEmail { get; init; }

    /// <summary>The version: the <c>ETag</c>, and the <c>If-Match</c> of a change.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}

/// <summary>Changes the profile of the own tenant (<c>PUT</c> with <c>If-Match</c>).</summary>
public sealed record ChangeTenantProfileRequest
{
    /// <summary>The display name.</summary>
    /// <example>Acme Europe</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }

    /// <summary>Who to contact; empty clears it.</summary>
    /// <example>Jo Peeters</example>
    [MaxLength(StringLengths.Name)]
    public string? ContactName { get; init; }

    /// <summary>The address to contact the tenant on; empty clears it.</summary>
    /// <example>jo@acme.example</example>
    [MaxLength(StringLengths.Email)]
    public string? ContactEmail { get; init; }
}
