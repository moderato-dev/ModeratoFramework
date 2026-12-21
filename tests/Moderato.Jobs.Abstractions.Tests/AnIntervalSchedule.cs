namespace Moderato.Jobs.Abstractions.Tests;

public sealed class AnIntervalSchedule
{
    [Theory]
    [InlineData(1, "* * * * *")]
    [InlineData(5, "*/5 * * * *")]
    [InlineData(30, "*/30 * * * *")]
    [InlineData(60, "0 * * * *")]
    [InlineData(120, "0 */2 * * *")]
    [InlineData(360, "0 */6 * * *")]
    [InlineData(1440, "0 0 * * *")]
    public void Is_the_clock_aligned_cron_expression_of_the_interval(int minutes, string expected) =>
        Assert.Equal(expected, JobSchedule.Every(TimeSpan.FromMinutes(minutes)).Expression);

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(7)]
    [InlineData(90)]
    [InlineData(300)]
    [InlineData(2880)]
    public void Rejects_an_interval_that_does_not_divide_an_hour_or_a_day(int minutes) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobSchedule.Every(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void Rejects_an_interval_that_is_not_a_whole_number_of_minutes() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobSchedule.Every(TimeSpan.FromSeconds(90)));

    [Fact]
    public void Runs_on_the_clock_in_the_time_zone_not_relative_to_the_start()
    {
        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

        var next = JobSchedule.Every(TimeSpan.FromHours(6))
            .GetNextOccurrence(
                DateTimeOffset.Parse("2026-01-10T04:30:00Z", System.Globalization.CultureInfo.InvariantCulture),
                brussels);

        Assert.Equal(
            DateTimeOffset.Parse("2026-01-10T06:00:00+01:00", System.Globalization.CultureInfo.InvariantCulture),
            next);
    }
}
