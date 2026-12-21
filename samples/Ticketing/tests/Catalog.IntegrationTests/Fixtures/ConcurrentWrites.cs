using System.Collections.Concurrent;
using Catalog.Domain.Shared.Performances;

namespace Catalog.IntegrationTests.Fixtures;

/// <summary>Performances whose next save is preceded by a concurrent change (once each).</summary>
public sealed class ConcurrentWrites
{
    private readonly ConcurrentDictionary<PerformanceId, bool> _pending = new();

    /// <summary>
    /// The next save of <paramref name="performanceId"/> meets a concurrent change saved between its load and save.
    /// </summary>
    /// <param name="performanceId">The performance.</param>
    public void Before(PerformanceId performanceId) => _pending[performanceId] = true;

    internal bool Take(PerformanceId performanceId) => _pending.TryRemove(performanceId, out _);
}
