using System.Reflection;
using Hangfire;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>
/// Why the adapter evaluates recurring schedules with the runtime (<see cref="JobSchedule.GetNextOccurrence"/>) instead
/// of Hangfire's recurring jobs: the Cronos copy inside Hangfire.Core 1.8.25 agrees on the spring gap and on fixed
/// daily times, but runs schedules with a step or range in the minute or hour field in both passes of the autumn
/// overlap, also when the hour is not <c>*</c> (<c>Every(2 hours)</c> included). Characterization of Hangfire's
/// internal type, by reflection.
/// </summary>
public sealed class ComparingHangfiresCronWithTheRuntime
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // 2026-03-29 02:00 CET -> 03:00 CEST; 2026-10-25 03:00 CEST -> 02:00 CET.
    private static readonly (DateTimeOffset From, DateTimeOffset To) SpringNight = (
        new(2026, 3, 28, 23, 0, 0, TimeSpan.Zero),
        new(2026, 3, 29, 4, 0, 0, TimeSpan.Zero));
    private static readonly (DateTimeOffset From, DateTimeOffset To) AutumnNight = (
        new(2026, 10, 24, 22, 0, 0, TimeSpan.Zero),
        new(2026, 10, 25, 4, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Both_run_a_daily_time_skipped_in_spring_once_at_the_end_of_the_gap()
    {
        Assert.Equal(Runtime("30 2 * * *", SpringNight), Cronos("30 2 * * *", SpringNight));
        Assert.Equal(
            [new DateTimeOffset(2026, 3, 29, 3, 0, 0, TimeSpan.FromHours(2))],
            Runtime("30 2 * * *", SpringNight));
    }

    [Fact]
    public void Both_run_a_daily_time_repeated_in_autumn_once_in_the_first_pass()
    {
        Assert.Equal(Runtime("30 2 * * *", AutumnNight), Cronos("30 2 * * *", AutumnNight));
        Assert.Equal(
            [new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours(2))],
            Runtime("30 2 * * *", AutumnNight));
    }

    [Fact]
    public void Both_run_an_hourly_schedule_in_both_passes_of_the_autumn_overlap()
    {
        Assert.Equal(Runtime("0 * * * *", AutumnNight), Cronos("0 * * * *", AutumnNight));
    }

    [Fact]
    public void Hangfire_runs_a_two_hourly_schedule_twice_at_the_repeated_hour_where_the_runtime_runs_it_once()
    {
        var schedule = JobSchedule.Every(TimeSpan.FromHours(2)).Expression;

        var extra = Assert.Single(Cronos(schedule, AutumnNight).Except(Runtime(schedule, AutumnNight)));

        Assert.Equal(new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.FromHours(1)), extra);
    }

    [Fact]
    public void Hangfire_runs_a_minute_step_within_a_fixed_hour_in_both_passes_where_the_runtime_runs_it_once()
    {
        Assert.Equal(
            [
                new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.FromHours(1)),
                new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours(1))
            ],
            Cronos("*/30 2 * * *", AutumnNight).Except(Runtime("*/30 2 * * *", AutumnNight)));
    }

    private static List<DateTimeOffset> Runtime(string cron, (DateTimeOffset From, DateTimeOffset To) window)
    {
        var schedule = JobSchedule.Cron(cron);
        var occurrences = new List<DateTimeOffset>();
        for (var next = schedule.GetNextOccurrence(
            window.From,
            Brussels); next <= window.To; next = schedule.GetNextOccurrence(next, Brussels))
        {
            occurrences.Add(next);
        }

        return occurrences;
    }

    private static List<DateTimeOffset> Cronos(string cron, (DateTimeOffset From, DateTimeOffset To) window)
    {
        var type = typeof(RecurringJob).Assembly.GetType("Cronos.CronExpression", throwOnError: true)!;
        var expression = type.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, [typeof(string)])!.Invoke(
            null,
            [cron]);
        var getNext = type.GetMethod(
            "GetNextOccurrence",
            [typeof(DateTimeOffset), typeof(TimeZoneInfo), typeof(bool)])!;
        var occurrences = new List<DateTimeOffset>();
        for (var next = (DateTimeOffset?)getNext.Invoke(expression, [window.From, Brussels, false]);
             next <= window.To;
             next = (DateTimeOffset?)getNext.Invoke(expression, [next.Value, Brussels, false]))
        {
            occurrences.Add(next.Value);
        }

        return occurrences;
    }
}
