using System.ComponentModel.DataAnnotations;
using Catalog.Domain.Shared.Performances;

namespace Catalog.Application.Contracts.Performances;

/// <summary>
/// The patchable fields of a performance (JSON Patch: a <c>test</c> of the current value before every <c>replace</c>). The title
/// changes while draft or on sale; the times only while draft.
/// </summary>
public sealed record PerformancePatch
{
    /// <summary>The title.</summary>
    /// <example>Swan Lake</example>
    [Required, MaxLength(PerformanceConstants.TitleMaxLength)]
    public required string Title { get; init; }

    /// <summary>The start.</summary>
    /// <example>2026-12-24T18:30:00+00:00</example>
    public required DateTimeOffset StartsAt { get; init; }

    /// <summary>The end.</summary>
    /// <example>2026-12-24T21:00:00+00:00</example>
    public required DateTimeOffset EndsAt { get; init; }
}
