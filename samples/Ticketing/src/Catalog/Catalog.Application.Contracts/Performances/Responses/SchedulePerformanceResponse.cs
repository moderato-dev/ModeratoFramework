using Catalog.Domain.Shared.Performances;

namespace Catalog.Application.Contracts.Performances.Responses;

/// <summary>The scheduled performance (a draft).</summary>
public sealed record SchedulePerformanceResponse
{
    /// <summary>The new performance's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public required PerformanceId PerformanceId { get; init; }
}
