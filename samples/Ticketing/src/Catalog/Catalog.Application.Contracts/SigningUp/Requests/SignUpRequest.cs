using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.MultiTenancy.Primitives;

namespace Catalog.Application.Contracts.SigningUp.Requests;

/// <summary>An organiser who starts with Ticketing: the organisation, its first admin and its first hall.</summary>
public sealed record SignUpRequest
{
    /// <summary>The organisation's name.</summary>
    /// <example>Initech Events</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string OrganisationName { get; init; }

    /// <summary>The organisation's readable name in URLs; unique.</summary>
    /// <example>initech-events</example>
    public required TenantSlug Slug { get; init; }

    /// <summary>The first admin: whoever signs in with this address, verified by the identity provider.</summary>
    /// <example>nora@initech.example</example>
    [Required, MaxLength(StringLengths.Default)]
    public required string AdminEmail { get; init; }

    /// <summary>The name of the first hall, with one row of ten seats to start from.</summary>
    /// <example>Main hall</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string HallName { get; init; }
}
