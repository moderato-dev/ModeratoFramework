using System.Collections.Concurrent;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.IntegrationTests.Fixtures;

public sealed class ConcurrentHolds
{
    private readonly ConcurrentDictionary<PerformanceId, string> _pending = new();
    public void Before(PerformanceId performanceId, string seat) => _pending[performanceId] = seat;

    internal string? Take(PerformanceId performanceId) => _pending.TryRemove(performanceId, out var seat) ? seat : null;
}
