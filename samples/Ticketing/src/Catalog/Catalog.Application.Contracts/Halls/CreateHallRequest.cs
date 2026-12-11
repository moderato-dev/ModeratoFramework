using System.ComponentModel.DataAnnotations;
using Catalog.Domain.Shared.Halls;

namespace Catalog.Application.Contracts.Halls;

/// <summary>A new hall: its name and seating (at most 500 seats, seat labels unique within the hall).</summary>
public sealed record CreateHallRequest
{
    /// <summary>The hall's name.</summary>
    /// <example>Main hall</example>
    [Required, MaxLength(HallConstants.NameMaxLength)]
    public required string Name { get; init; }

    /// <summary>The zones, in order.</summary>
    /// <example>[{"name":"Stalls","rows":[{"label":"A","seats":["A1","A2","A3"]}]}]</example>
    [Required, MinLength(1)]
    public required IReadOnlyList<ZoneLayout> Zones { get; init; }
}
