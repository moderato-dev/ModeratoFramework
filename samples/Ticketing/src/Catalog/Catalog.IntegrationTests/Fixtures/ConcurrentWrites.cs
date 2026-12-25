using System.Collections.Concurrent;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;

namespace Catalog.IntegrationTests.Fixtures;

public sealed class ConcurrentWrites
{
    private readonly ConcurrentDictionary<PerformanceId, bool> _pending = new();
    private readonly ConcurrentDictionary<HallId, bool> _schedules = new();
    public void Before(PerformanceId performanceId) => _pending[performanceId] = true;

    internal bool Take(PerformanceId performanceId) => _pending.TryRemove(performanceId, out _);

    public void BeforeSchedulingIn(HallId hallId) => _schedules[hallId] = true;

    internal bool TakeSchedulingIn(HallId hallId) => _schedules.TryRemove(hallId, out _);
}
