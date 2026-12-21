using System.Collections.Concurrent;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.IntegrationTests.Fixtures;

/// <summary>Seatings whose next save is preceded by another buyer's hold of a seat (once each).</summary>
public sealed class ConcurrentHolds
{
    private readonly ConcurrentDictionary<PerformanceId, string> _pending = new();

    /// <summary>
    /// The next save of <paramref name="performanceId"/>'s seating meets another buyer's hold of
    /// <paramref name="seat"/>, saved between its load and save.
    /// </summary>
    public void Before(PerformanceId performanceId, string seat) => _pending[performanceId] = seat;

    internal string? Take(PerformanceId performanceId) => _pending.TryRemove(performanceId, out var seat) ? seat : null;
}
