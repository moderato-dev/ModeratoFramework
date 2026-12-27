namespace Moderato.Notifications.Abstractions;

/// <summary>When mail of a type is sent: at once, in a summary mail on a schedule, or never.</summary>
public sealed record NotificationFrequency
{
    private NotificationFrequency(string name, int hour, IReadOnlyList<DayOfWeek> days)
    {
        Name = name;
        Hour = hour;
        Days = days;
    }

    /// <summary>At once, one mail per notification.</summary>
    public static NotificationFrequency Now { get; } = new("now", 0, []);

    /// <summary>One summary mail a day, at 8:00 in the time zone of the user.</summary>
    public static NotificationFrequency Daily { get; } = Schedule(8, Enum.GetValues<DayOfWeek>());

    /// <summary>One summary mail a week, on Monday at 8:00.</summary>
    public static NotificationFrequency Weekly { get; } = Schedule(8, DayOfWeek.Monday);

    /// <summary>No mail; other channels stay.</summary>
    public static NotificationFrequency Off { get; } = new("off", 0, []);

    /// <summary>The name: <c>now</c>, <c>off</c> or <c>schedule</c>; stored with the preference.</summary>
    public string Name { get; }

    /// <summary>The hour of a schedule, in the time zone of the user.</summary>
    public int Hour { get; }

    /// <summary>The days of a schedule.</summary>
    public IReadOnlyList<DayOfWeek> Days { get; }

    /// <summary>Whether this is a summary mail on a schedule.</summary>
    public bool IsSummary => Name == "schedule";

    /// <summary>An own schedule, such as Monday and Thursday at 8.</summary>
    /// <param name="hour">The hour, 0 to 23.</param>
    /// <param name="days">At least one day.</param>
    /// <returns>The frequency.</returns>
    public static NotificationFrequency Schedule(int hour, params DayOfWeek[] days)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hour);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(hour, 23);
        ArgumentOutOfRangeException.ThrowIfZero(days.Length);
        return new("schedule", hour, days.Distinct().Order().ToArray());
    }

    /// <inheritdoc />
    public bool Equals(NotificationFrequency? other) =>
        other is not null && Name == other.Name && Hour == other.Hour && Days.SequenceEqual(other.Days);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Name, Hour, Days.Count);
}
