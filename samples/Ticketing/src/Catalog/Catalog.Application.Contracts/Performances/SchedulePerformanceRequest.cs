using System.ComponentModel.DataAnnotations;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;

namespace Catalog.Application.Contracts.Performances;

/// <summary>A new performance in a hall: in the future, at least 60 minutes from the hall's other performances.</summary>
public sealed record SchedulePerformanceRequest
{
    /// <summary>The hall.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    [Required]
    public required HallId HallId { get; init; }

    /// <summary>The title.</summary>
    /// <example>Swan Lake</example>
    [Required, MaxLength(PerformanceConstants.TitleMaxLength)]
    public required string Title { get; init; }

    /// <summary>The start (ISO 8601 with offset; stored in UTC).</summary>
    /// <example>2026-12-24T19:30:00+01:00</example>
    [Required]
    public required DateTimeOffset StartsAt { get; init; }

    /// <summary>The end; after the start.</summary>
    /// <example>2026-12-24T22:00:00+01:00</example>
    [Required]
    public required DateTimeOffset EndsAt { get; init; }
}
