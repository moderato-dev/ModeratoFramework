namespace Moderato.Jobs.Hangfire;

/// <summary>
/// Hangfire's schedule keeps whole seconds and truncates: run times are rounded up so a job never runs early.
/// </summary>
internal static class HangfireSchedule
{
    /// <summary>
    /// The first whole second at or after <paramref name="runAt"/>, in UTC, for <c>ScheduledState</c>.
    /// </summary>
    public static DateTime NotBefore(DateTimeOffset runAt)
    {
        var utc = runAt.UtcDateTime;
        var remainder = utc.Ticks % TimeSpan.TicksPerSecond;
        return remainder == 0 ? utc : utc.AddTicks(TimeSpan.TicksPerSecond - remainder);
    }
}
