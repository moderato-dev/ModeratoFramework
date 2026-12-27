using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;

namespace Catalog.Application.Contracts.Performances.Responses;

/// <summary>A performance in a list.</summary>
public sealed record PerformanceListItem
{
    /// <summary>The performance's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public required PerformanceId PerformanceId { get; init; }

    /// <summary>Its hall.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required HallId HallId { get; init; }

    /// <summary>The title.</summary>
    /// <example>Swan Lake</example>
    public required string Title { get; init; }

    /// <summary>The start, UTC.</summary>
    /// <example>2026-12-24T18:30:00+00:00</example>
    public required DateTimeOffset StartsAt { get; init; }

    /// <summary>The end, UTC.</summary>
    /// <example>2026-12-24T21:00:00+00:00</example>
    public required DateTimeOffset EndsAt { get; init; }

    /// <summary>Where it is in its life.</summary>
    /// <example>OnSale</example>
    public required PerformanceState State { get; init; }
}
