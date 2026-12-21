using Catalog.Domain.Shared.Performances;

namespace Catalog.Domain.Performances;

public sealed record ScheduledSlot(PerformanceId PerformanceId, PerformanceTimes Times);
