namespace Moderato.Jobs.Hangfire;

// Hangfire's schedule truncates to whole seconds: rounded up, so a job never runs early.
internal static class HangfireSchedule
{
    public static DateTime NotBefore(DateTimeOffset runAt)
    {
        var utc = runAt.UtcDateTime;
        var remainder = utc.Ticks % TimeSpan.TicksPerSecond;
        return remainder == 0 ? utc : utc.AddTicks(TimeSpan.TicksPerSecond - remainder);
    }
}
