using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Domain.Performances;

/// <summary>When a performance takes place, in UTC; it ends after it starts.</summary>
public sealed record PerformanceTimes
{
    private static readonly TimeSpan Turnaround = TimeSpan.FromMinutes(PerformanceConstants.TurnaroundMinutes);

    private PerformanceTimes(DateTimeOffset start, DateTimeOffset end)
    {
        Start = start;
        End = end;
    }

    /// <summary>The start, UTC.</summary>
    public DateTimeOffset Start { get; }

    /// <summary>The end, UTC.</summary>
    public DateTimeOffset End { get; }

    /// <summary>Checks raw input at the edge; converts to UTC.</summary>
    /// <param name="start">The start.</param>
    /// <param name="end">The end.</param>
    /// <returns>The times, or why they are not valid.</returns>
    public static Result<PerformanceTimes, PerformanceErrors.InvalidTimes> Create(
        DateTimeOffset start,
        DateTimeOffset end)
    {
        if (end <= start)
            return new PerformanceErrors.InvalidTimes();

        return new PerformanceTimes(start.ToUniversalTime(), end.ToUniversalTime());
    }

    /// <summary>Rebuilds stored times without checks.</summary>
    /// <param name="start">The start.</param>
    /// <param name="end">The end.</param>
    /// <returns>The times.</returns>
    public static PerformanceTimes FromStorage(DateTimeOffset start, DateTimeOffset end) =>
        new(start.ToUniversalTime(), end.ToUniversalTime());

    /// <summary>
    /// Whether two performances in one hall are too close: they overlap, or leave less than the turnaround
    /// (<see cref="PerformanceConstants.TurnaroundMinutes"/>) between the end of one and the start of the other.
    /// </summary>
    /// <param name="other">The other performance's times.</param>
    /// <returns><see langword="true"/> when they clash.</returns>
    public bool ClashesWith(PerformanceTimes other)
    {
        return Start < other.End + Turnaround && other.Start < End + Turnaround;
    }

    /// <summary>
    /// The window in which another performance would clash: the times widened by the turnaround on both sides.
    /// </summary>
    /// <returns>From and to.</returns>
    public (DateTimeOffset From, DateTimeOffset To) ClashWindow() => (Start - Turnaround, End + Turnaround);
}
