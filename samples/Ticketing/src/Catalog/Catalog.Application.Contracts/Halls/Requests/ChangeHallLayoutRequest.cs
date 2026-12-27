using System.ComponentModel.DataAnnotations;

namespace Catalog.Application.Contracts.Halls.Requests;

/// <summary>
/// The hall's new seating; replaces the old one (not while performances are still to come in the hall).
/// </summary>
public sealed record ChangeHallLayoutRequest
{
    /// <summary>The zones, in order.</summary>
    /// <example>[{"name":"Stalls","rows":[{"label":"A","seats":["A1","A2","A3"]}]}]</example>
    [Required, MinLength(1)]
    public required IReadOnlyList<ZoneLayout> Zones { get; init; }
}
