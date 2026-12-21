using System.Collections.Concurrent;
using Catalog.Domain.Shared.Performances;

namespace Catalog.IntegrationTests.Fixtures;

public sealed class ConcurrentWrites
{
    private readonly ConcurrentDictionary<PerformanceId, bool> _pending = new();
    public void Before(PerformanceId performanceId) => _pending[performanceId] = true;

    internal bool Take(PerformanceId performanceId) => _pending.TryRemove(performanceId, out _);
}
