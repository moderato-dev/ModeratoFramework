using System.ComponentModel.DataAnnotations;
using Catalog.Domain.Shared.Halls;

namespace Catalog.Application.Contracts.Halls;

/// <summary>A zone of a hall: one price per ticket type, with its rows.</summary>
public sealed record ZoneLayout
{
    /// <summary>The zone's name; unique within the hall.</summary>
    /// <example>Stalls</example>
    [Required, MaxLength(HallConstants.ZoneNameMaxLength)]
    public required string Name { get; init; }

    /// <summary>The rows in order.</summary>
    /// <example>[{"label":"A","seats":["A1","A2","A3"]}]</example>
    [Required, MinLength(1)]
    public required IReadOnlyList<RowLayout> Rows { get; init; }
}
