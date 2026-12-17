using System.ComponentModel.DataAnnotations;
using Catalog.Domain.Shared.Halls;

namespace Catalog.Application.Contracts.Halls;

/// <summary>A row of seats in a zone.</summary>
public sealed record RowLayout
{
    /// <summary>The row's label.</summary>
    /// <example>A</example>
    [Required, MaxLength(HallConstants.LabelMaxLength)]
    public required string Label { get; init; }

    /// <summary>The seat labels in order; unique within the hall.</summary>
    /// <example>["A1","A2","A3"]</example>
    [Required, MinLength(1)]
    public required IReadOnlyList<string> Seats { get; init; }
}
