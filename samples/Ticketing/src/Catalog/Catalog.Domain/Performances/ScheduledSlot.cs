using Catalog.Domain.Shared.Performances;

namespace Catalog.Domain.Performances;

/// <summary>Another performance that occupies the hall (draft or on sale), for the turnaround rule.</summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="Times">When it takes place.</param>
public sealed record ScheduledSlot(PerformanceId PerformanceId, PerformanceTimes Times);
