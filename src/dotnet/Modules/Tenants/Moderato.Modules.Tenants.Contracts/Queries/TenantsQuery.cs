using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Tenants.Contracts.Queries;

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
