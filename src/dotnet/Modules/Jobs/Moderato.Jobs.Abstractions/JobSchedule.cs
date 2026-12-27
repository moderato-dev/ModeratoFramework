namespace Moderato.Jobs.Abstractions;

/// <summary>When a recurring job runs: a 5-field cron expression in an IANA time zone. A local time in the spring gap
/// runs once, at its end; one in the autumn overlap runs once, in the first pass, except for a schedule that runs every
/// hour.</summary>
public readonly record struct JobSchedule
{
    private readonly CronExpression? _cron;

    private JobSchedule(string expression, CronExpression cron)
    {
        Expression = expression;
        _cron = cron;
    }

    /// <summary>The 5-field cron expression, fields separated by one space (<c>*/5 * * * *</c>).</summary>
    public string Expression { get; }

    /// <summary>A cron schedule, <c>minute hour day-of-month month day-of-week</c>: <c>*</c>, values, ranges, steps and
    /// lists; month and day names; Sunday is 0 or 7. Restrict the day of month or of week, not both. No seconds,
    /// <c>?</c>, <c>L</c>, <c>W</c> or <c>#</c>.</summary>
    /// <returns>The schedule.</returns>
    /// <exception cref="ArgumentException">The expression is not supported or never occurs.</exception>
    public static JobSchedule Cron(string fiveFieldCron)
    {
        ArgumentNullException.ThrowIfNull(fiveFieldCron);
        var fields = fiveFieldCron.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        try
        {
            return new JobSchedule(string.Join(' ', fields), CronExpression.Parse(fields));
        }
        catch (ArgumentException exception)
        {
            throw new ArgumentException(
                $"Unsupported cron expression '{fiveFieldCron}': {exception.Message}",
                nameof(fiveFieldCron),
                exception);
        }
    }

    /// <summary>A fixed interval aligned to the clock (15 minutes = :00, :15, :30, :45): whole minutes that divide an
    /// hour, or hours that divide a day. Use <see cref="Cron"/> for anything else.</summary>
    /// <param name="interval">1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30 minutes or 1, 2, 3, 4, 6, 8, 12, 24 hours.</param>
    /// <returns>The schedule, as its cron expression (<c>*/15 * * * *</c>).</returns>
    /// <exception cref="ArgumentOutOfRangeException">The interval cannot be aligned to the clock.</exception>
    public static JobSchedule Every(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero || interval.Ticks % TimeSpan.TicksPerMinute != 0)
        {
            throw NotAligned(interval);
        }

        var minutes = (long)interval.TotalMinutes;
        if (minutes < 60)
        {
            return 60 % minutes != 0
                ? throw NotAligned(interval)
                : Cron(minutes == 1 ? "* * * * *" : $"*/{minutes} * * * *");
        }

        var hours = minutes / 60;
        if (minutes % 60 != 0 || hours > 24 || 24 % hours != 0)
        {
            throw NotAligned(interval);
        }

        return Cron(hours switch { 1 => "0 * * * *", 24 => "0 0 * * *", _ => $"0 */{hours} * * *" });
    }

    /// <summary>The first occurrence strictly after <paramref name="after"/>.</summary>
    /// <param name="after">The instant to start from (any offset).</param>
    /// <param name="timeZone">The time zone the schedule is evaluated in.</param>
    /// <returns>The occurrence, with the time zone's offset at that instant.</returns>
    /// <exception cref="InvalidOperationException">The schedule is <see langword="default"/>.</exception>
    public DateTimeOffset GetNextOccurrence(DateTimeOffset after, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var cron = _cron ?? throw new InvalidOperationException(
            "A default JobSchedule has no expression; use JobSchedule.Cron or Every.");

        // Start a few hours back: in an autumn overlap an earlier local time can still come later (second pass). First
        // instants never decrease in local order: stop once past the best.
        var local = TimeZoneInfo.ConvertTime(after, timeZone).DateTime;
        var cursor = new DateTime(
            local.Year,
            local.Month,
            local.Day,
            local.Hour,
            local.Minute,
            0,
            DateTimeKind.Unspecified).AddHours(-3);
        DateTimeOffset? best = null;
        while (true)
        {
            var match = cron.NextMatch(cursor);
            var (first, second) = ToInstants(match, timeZone);
            if (best is { } found && first > found)
            {
                return TimeZoneInfo.ConvertTime(found, timeZone);
            }

            if (first > after && (best is null || first < best))
            {
                best = first;
            }

            if (cron.IsEveryHour && second is { } repeated && repeated > after && (best is null || repeated < best))
            {
                best = repeated;
            }

            cursor = match.AddMinutes(1);
        }
    }

    /// <summary>The cron expression.</summary>
    /// <returns><see cref="Expression"/>.</returns>
    public override string ToString() => Expression;

    /// <summary>Schedules are equal when their expressions are.</summary>
    /// <param name="other">The other schedule.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public bool Equals(JobSchedule other) => string.Equals(Expression, other.Expression, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override int GetHashCode() => Expression is null ? 0 : StringComparer.Ordinal.GetHashCode(Expression);

    // First: the earliest instant of the local time (a gap moves it to the end of the gap). Second: the later instant
    // of a local time that occurs twice.
    private static (DateTimeOffset First, DateTimeOffset? Second) ToInstants(DateTime local, TimeZoneInfo timeZone)
    {
        if (timeZone.IsInvalidTime(local))
        {
            var valid = local.AddMinutes(1);
            while (timeZone.IsInvalidTime(valid))
            {
                valid = valid.AddMinutes(1);
            }

            return (new DateTimeOffset(valid, timeZone.GetUtcOffset(valid)), null);
        }

        if (timeZone.IsAmbiguousTime(local))
        {
            var offsets = timeZone.GetAmbiguousTimeOffsets(local);
            return (new DateTimeOffset(local, offsets.Max()), new DateTimeOffset(local, offsets.Min()));
        }

        return (new DateTimeOffset(local, timeZone.GetUtcOffset(local)), null);
    }

    private static ArgumentOutOfRangeException NotAligned(TimeSpan interval) =>
        new(
            nameof(interval),
            interval,
            "Every needs whole minutes dividing an hour or whole hours dividing a day; use JobSchedule.Cron "
            + "otherwise.");
}
