using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Tenants.Contracts.Requests;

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
