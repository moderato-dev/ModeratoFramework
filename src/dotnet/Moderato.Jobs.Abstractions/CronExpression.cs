using System.Globalization;
using System.Numerics;

namespace Moderato.Jobs.Abstractions;

/// <summary>
/// A parsed 5-field cron expression: minute, hour, day of month, month, day of week. Per field: <c>*</c>, a value, a
/// range <c>a-b</c>, a step <c>*/n</c>, <c>a-b/n</c> or <c>a/n</c>, and lists of those. Months and days of week also by
/// three-letter English name; day of week 0–7, 0 and 7 being Sunday. Not supported: <c>?</c>, <c>L</c>, <c>W</c>,
/// <c>#</c>, seconds, years, and restricting both day of month and day of week (dialects disagree on how they combine).
/// </summary>
internal sealed class CronExpression
{
    // Feb 29 can be 8 years apart (2096 → 2104).
    private const int MaxDaysToSearch = (366 * 8) + 2;

    private const uint AllHours = (1u << 24) - 1;

    private static readonly string[] MonthNames = [
        "",
        "JAN",
        "FEB",
        "MAR",
        "APR",
        "MAY",
        "JUN",
        "JUL",
        "AUG",
        "SEP",
        "OCT",
        "NOV",
        "DEC"
    ];
    private static readonly string[] DayNames = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];
    private static readonly int[] MaxDaysPerMonth = [0, 31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];

    private readonly ulong _minutes;
    private readonly ulong _hours;
    private readonly ulong _daysOfMonth;
    private readonly ulong _months;
    private readonly ulong _daysOfWeek;
    private readonly bool _isDayOfMonthRestricted;
    private readonly bool _isDayOfWeekRestricted;

    private CronExpression(ulong minutes, ulong hours, ulong daysOfMonth, ulong months, ulong daysOfWeek)
    {
        _minutes = minutes;
        _hours = hours;
        _daysOfMonth = daysOfMonth;
        _months = months;
        _daysOfWeek = daysOfWeek;
        _isDayOfMonthRestricted = daysOfMonth != Range(1, 31);
        _isDayOfWeekRestricted = daysOfWeek != Range(0, 6);
    }

    /// <summary>Every hour of the day matches: the schedule is about elapsed time, not a time of day.</summary>
    public bool IsEveryHour => _hours == AllHours;

    /// <summary>Parses an expression.</summary>
    /// <param name="fields">The five fields.</param>
    /// <returns>The expression.</returns>
    /// <exception cref="ArgumentException">The expression is not supported.</exception>
    public static CronExpression Parse(string[] fields)
    {
        if (fields.Length != 5)
        {
            throw Invalid($"Expected 5 fields (minute hour day-of-month month day-of-week), got {fields.Length}.");
        }

        var minutes = ParseField(fields[0], "minute", 0, 59, names: null);
        var hours = ParseField(fields[1], "hour", 0, 23, names: null);
        var daysOfMonth = ParseField(fields[2], "day of month", 1, 31, names: null);
        var months = ParseField(fields[3], "month", 1, 12, MonthNames);
        var daysOfWeek = ParseField(fields[4], "day of week", 0, 7, DayNames);
        if ((daysOfWeek & (1UL << 7)) != 0)
        {
            daysOfWeek = (daysOfWeek | 1UL) & ~(1UL << 7);
        }

        var expression = new CronExpression(minutes, hours, daysOfMonth, months, daysOfWeek);
        if (expression._isDayOfMonthRestricted && expression._isDayOfWeekRestricted)
        {
            throw Invalid("Restrict either the day of month or the day of week, not both; use * for the other.");
        }

        if (!expression.CanMatchADay())
        {
            throw Invalid("The day of month never occurs in the given months.");
        }

        return expression;
    }

    /// <summary>
    /// The first matching minute at or after <paramref name="from"/> (local wall-clock time, seconds ignored).
    /// </summary>
    /// <param name="from">The local time to start from.</param>
    /// <returns>The matching local time.</returns>
    public DateTime NextMatch(DateTime from)
    {
        var date = from.Date;
        var startHour = from.Hour;
        var startMinute = from.Minute;
        for (var day = 0; day < MaxDaysToSearch; day++, date = date.AddDays(1), startHour = 0, startMinute = 0)
        {
            if (!MatchesDay(date))
            {
                continue;
            }

            for (var hour = startHour; hour < 24; hour++)
            {
                if ((_hours & (1UL << hour)) == 0)
                {
                    continue;
                }

                var firstMinute = hour == startHour ? startMinute : 0;
                var remaining = _minutes >> firstMinute;
                if (remaining != 0)
                {
                    return date.AddHours(hour).AddMinutes(firstMinute + BitOperations.TrailingZeroCount(remaining));
                }
            }
        }

        throw new InvalidOperationException("The cron expression has no occurrence; Parse rejects such expressions.");
    }

    private bool MatchesDay(DateTime date) =>
        (_months & (1UL << date.Month)) != 0
        && (_daysOfMonth & (1UL << date.Day)) != 0
        && (_daysOfWeek & (1UL << (int)date.DayOfWeek)) != 0;

    private bool CanMatchADay()
    {
        for (var month = 1; month <= 12; month++)
        {
            if ((_months & (1UL << month)) != 0 && (_daysOfMonth & Range(1, MaxDaysPerMonth[month])) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static ulong ParseField(string field, string name, int min, int max, string[]? names)
    {
        var mask = 0UL;
        foreach (var item in field.Split(','))
        {
            mask |= ParseItem(item, name, min, max, names);
        }

        return mask;
    }

    private static ulong ParseItem(string item, string name, int min, int max, string[]? names)
    {
        var slash = item.IndexOf('/', StringComparison.Ordinal);
        var range = slash < 0 ? item : item[..slash];
        var step = 1;
        if (slash >= 0 && (!int.TryParse(
            item[(slash + 1)..],
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out step) || step < 1))
        {
            throw Invalid($"Invalid step in the {name} field: '{item}'.");
        }

        int from, to;
        if (range == "*")
        {
            (from, to) = (min, max);
        }
        else if (range.IndexOf('-', StringComparison.Ordinal) is var dash and > 0)
        {
            from = ParseValue(range[..dash], name, min, max, names);
            to = ParseValue(range[(dash + 1)..], name, min, max, names);
            if (from > to)
            {
                throw Invalid($"Range '{range}' in the {name} field goes backwards.");
            }
        }
        else
        {
            from = ParseValue(range, name, min, max, names);
            to = slash >= 0 ? max : from;
        }

        var mask = 0UL;
        for (var value = from; value <= to; value += step)
        {
            mask |= 1UL << value;
        }

        return mask;
    }

    private static int ParseValue(string text, string name, int min, int max, string[]? names)
    {
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            return value >= min && value <= max
                ? value
                : throw Invalid($"{value} is outside {min}–{max} in the {name} field.");
        }

        var index = names is null
            ? -1
            : Array.FindIndex(names, n => n.Length > 0 && string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : throw Invalid($"'{text}' is not a value of the {name} field.");
    }

    private static ulong Range(int from, int to) => ((1UL << (to - from + 1)) - 1) << from;

    private static ArgumentException Invalid(string message) => new(message);
}
