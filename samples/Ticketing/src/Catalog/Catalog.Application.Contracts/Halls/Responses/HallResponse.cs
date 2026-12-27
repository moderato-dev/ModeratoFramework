using Catalog.Domain.Shared.Halls;

namespace Catalog.Application.Contracts.Halls.Responses;

/// <summary>A hall with its seating; <see cref="Version"/> is the ETag.</summary>
public sealed record HallResponse
{
    /// <summary>The hall's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required HallId HallId { get; init; }

    /// <summary>The hall's name.</summary>
    /// <example>Main hall</example>
    public required string Name { get; init; }

    /// <summary>The number of seats.</summary>
    /// <example>3</example>
    public required int Capacity { get; init; }

    /// <summary>The zones, in order.</summary>
    /// <example>[{"name":"Stalls","rows":[{"label":"A","seats":["A1","A2","A3"]}]}]</example>
    public required IReadOnlyList<ZoneLayout> Zones { get; init; }

    /// <summary>The hall's version: send it back in <c>If-Match</c> to change the layout.</summary>
    /// <example>1</example>
    public required long Version { get; init; }
}
