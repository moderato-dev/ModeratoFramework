using Moderato.Units.Primitives;

namespace Catalog.Application.Contracts.Venues.Responses;

/// <summary>The new venue.</summary>
public sealed record CreateVenueResponse
{
    /// <summary>Its ID: links and references store this, never the slug.</summary>
    /// <example>0193c000-0000-7000-8000-000000000001</example>
    public required UnitId VenueId { get; init; }
}
