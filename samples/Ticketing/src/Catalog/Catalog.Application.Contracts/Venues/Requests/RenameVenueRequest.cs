using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Moderato.Units.Primitives;

namespace Catalog.Application.Contracts.Venues.Requests;

/// <summary>Changes the name and the slug of a venue.</summary>
public sealed record RenameVenueRequest
{
    /// <summary>The readable name in URLs; the old one keeps redirecting.</summary>
    /// <example>city-theatre</example>
    public required UnitSlug Slug { get; init; }

    /// <summary>The name people read.</summary>
    /// <example>City Theatre</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string Name { get; init; }
}
