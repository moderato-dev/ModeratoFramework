using System.Globalization;

namespace Moderato.Jobs.Abstractions.Tests;

/// <summary>
/// Europe/Brussels, 2026: on 29 March local time jumps from 02:00 to 03:00 (01:00 UTC); on 25 October it falls back
/// from 03:00 to 02:00 (01:00 UTC), so 02:00–02:59 happens twice (+02:00, then +01:00).
/// </summary>
public sealed class AScheduleAcrossDaylightSavingTime
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    private static DateTimeOffset At(string iso) => DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture);

    private static List<DateTimeOffset> Occurrences(string cron, string after, string until)
    {
        var schedule = JobSchedule.Cron(cron);
        var result = new List<DateTimeOffset>();
        for (var next = schedule.GetNextOccurrence(
            At(after),
            Brussels); next <= At(until); next = schedule.GetNextOccurrence(next, Brussels))
        {
            result.Add(next);
        }

        return result;
    }

    [Fact]
    public void Resolves_iana_time_zone_ids_on_every_platform() =>
        Assert.Equal(TimeSpan.FromHours(1), TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels").BaseUtcOffset);

    [Fact]
    public void Runs_a_local_time_skipped_by_the_spring_gap_once_at_the_end_of_the_gap() =>
        Assert.Equal(
            [At("2026-03-28T02:30:00+01:00"), At("2026-03-29T03:00:00+02:00"), At("2026-03-30T02:30:00+02:00")],
            Occurrences("30 2 * * *", "2026-03-28T00:00:00Z", "2026-03-30T12:00:00Z"));

    [Fact]
    public void Runs_every_occurrence_inside_the_spring_gap_once_together_at_the_end_of_the_gap() =>
        Assert.Equal(
            [At("2026-03-29T01:30:00+01:00"), At("2026-03-29T03:00:00+02:00"), At("2026-03-29T03:30:00+02:00")],
            Occurrences("*/30 * * * *", "2026-03-29T00:15:00Z", "2026-03-29T01:30:00Z"));

    [Fact]
    public void Runs_a_fixed_local_time_repeated_by_the_autumn_overlap_once_in_the_first_pass() =>
        Assert.Equal(
            [At("2026-10-24T02:30:00+02:00"), At("2026-10-25T02:30:00+02:00"), At("2026-10-26T02:30:00+01:00")],
            Occurrences("30 2 * * *", "2026-10-23T12:00:00Z", "2026-10-26T12:00:00Z"));

    [Fact]
    public void Runs_an_every_hour_schedule_in_both_passes_of_the_autumn_overlap() =>
        Assert.Equal(
            [
                At("2026-10-25T01:30:00+02:00"), At("2026-10-25T02:00:00+02:00"), At("2026-10-25T02:30:00+02:00"),
                At("2026-10-25T02:00:00+01:00"), At("2026-10-25T02:30:00+01:00"), At("2026-10-25T03:00:00+01:00"),
            ],
            Occurrences("*/30 * * * *", "2026-10-24T23:15:00Z", "2026-10-25T02:00:00Z"));

    [Fact]
    public void Finds_a_second_pass_occurrence_when_evaluated_from_inside_the_first_pass() =>
        Assert.Equal(
            At("2026-10-25T02:10:00+01:00"),
            JobSchedule.Cron("10 * * * *").GetNextOccurrence(At("2026-10-25T02:50:00+02:00"), Brussels));
}
