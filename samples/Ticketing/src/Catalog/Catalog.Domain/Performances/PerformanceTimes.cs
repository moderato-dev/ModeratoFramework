using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Domain.Performances;

public sealed record PerformanceTimes
{
    private static readonly TimeSpan Turnaround = TimeSpan.FromMinutes(PerformanceConstants.TurnaroundMinutes);

    private PerformanceTimes(DateTimeOffset start, DateTimeOffset end)
    {
        Start = start;
        End = end;
    }

    public DateTimeOffset Start { get; }

    public DateTimeOffset End { get; }

    public static Result<PerformanceTimes, PerformanceErrors.InvalidTimes> Create(
        DateTimeOffset start,
        DateTimeOffset end)
    {
        if (end <= start)
            return new PerformanceErrors.InvalidTimes();

        return new PerformanceTimes(start.ToUniversalTime(), end.ToUniversalTime());
    }

    public static PerformanceTimes FromStorage(DateTimeOffset start, DateTimeOffset end) =>
        new(start.ToUniversalTime(), end.ToUniversalTime());

    public bool ClashesWith(PerformanceTimes other)
    {
        return Start < other.End + Turnaround && other.Start < End + Turnaround;
    }

    public (DateTimeOffset From, DateTimeOffset To) ClashWindow() => (Start - Turnaround, End + Turnaround);
}
