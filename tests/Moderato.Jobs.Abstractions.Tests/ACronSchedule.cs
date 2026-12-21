namespace Moderato.Jobs.Abstractions.Tests;

public sealed class ACronSchedule
{
    private static DateTimeOffset Utc(string iso) =>
        DateTimeOffset.Parse(iso, System.Globalization.CultureInfo.InvariantCulture);

    private static DateTimeOffset NextUtc(string cron, string after) =>
        JobSchedule.Cron(cron).GetNextOccurrence(Utc(after), TimeZoneInfo.Utc);

    [Theory]
    [InlineData("* * * * *", "2026-01-01T10:00:00Z", "2026-01-01T10:01:00Z")]
    [InlineData("* * * * *", "2026-01-01T10:00:30Z", "2026-01-01T10:01:00Z")]
    [InlineData("*/5 * * * *", "2026-01-01T10:02:00Z", "2026-01-01T10:05:00Z")]
    [InlineData("*/5 * * * *", "2026-01-01T10:05:00Z", "2026-01-01T10:10:00Z")]
    [InlineData("0 3 * * *", "2026-01-01T03:00:00Z", "2026-01-02T03:00:00Z")]
    [InlineData("15,45 8-9 * * *", "2026-01-01T08:50:00Z", "2026-01-01T09:15:00Z")]
    [InlineData("0 0 1 * *", "2026-01-15T00:00:00Z", "2026-02-01T00:00:00Z")]
    [InlineData("0 0 * * 1", "2026-01-01T00:00:00Z", "2026-01-05T00:00:00Z")]
    [InlineData("0 0 * * 7", "2026-01-01T00:00:00Z", "2026-01-04T00:00:00Z")]
    [InlineData("0 0 * * 0", "2026-01-01T00:00:00Z", "2026-01-04T00:00:00Z")]
    [InlineData("0 9 * * MON-FRI", "2026-01-02T10:00:00Z", "2026-01-05T09:00:00Z")]
    [InlineData("0 0 1 jan,jul *", "2026-02-01T00:00:00Z", "2026-07-01T00:00:00Z")]
    [InlineData("10-20/5 * * * *", "2026-01-01T10:16:00Z", "2026-01-01T10:20:00Z")]
    [InlineData("50/5 * * * *", "2026-01-01T10:56:00Z", "2026-01-01T11:50:00Z")]
    [InlineData("0 0 29 2 *", "2026-01-01T00:00:00Z", "2028-02-29T00:00:00Z")]
    public void Returns_the_first_matching_minute_strictly_after_the_given_instant(
        string cron,
        string after,
        string expected) =>
        Assert.Equal(Utc(expected), NextUtc(cron, after));

    [Fact]
    public void Evaluates_an_instant_with_any_offset_by_the_moment_it_denotes()
    {
        var next = JobSchedule.Cron("0 12 * * *").GetNextOccurrence(Utc("2026-01-01T13:00:00+02:00"), TimeZoneInfo.Utc);

        Assert.Equal(Utc("2026-01-01T12:00:00Z"), next);
    }

    [Theory]
    [InlineData("")]
    [InlineData("* * * *")]
    [InlineData("* * * * * *")]
    [InlineData("60 * * * *")]
    [InlineData("* 24 * * *")]
    [InlineData("* * 0 * *")]
    [InlineData("* * 32 * *")]
    [InlineData("* * * 13 *")]
    [InlineData("* * * * 8")]
    [InlineData("5-1 * * * *")]
    [InlineData("*/0 * * * *")]
    [InlineData("a * * * *")]
    [InlineData("1,,2 * * * *")]
    [InlineData("? * * * *")]
    [InlineData("0 0 L * *")]
    [InlineData("0 0 * * 1#2")]
    [InlineData("0 0 30 2 *")]
    public void Rejects_an_expression_outside_the_supported_five_field_dialect(string cron) =>
        Assert.Throws<ArgumentException>(() => JobSchedule.Cron(cron));

    [Fact]
    public void Rejects_an_expression_restricting_both_day_of_month_and_day_of_week()
    {
        var exception = Assert.Throws<ArgumentException>(() => JobSchedule.Cron("0 0 13 * 5"));

        Assert.Contains("day of month", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Keeps_the_expression_with_single_spaces_as_its_text()
    {
        var schedule = JobSchedule.Cron("  */5   * * * * ");

        Assert.Equal("*/5 * * * *", schedule.Expression);
        Assert.Equal("*/5 * * * *", schedule.ToString());
    }

    [Fact]
    public void Equals_a_schedule_with_the_same_expression() =>
        Assert.Equal(JobSchedule.Cron("*/5 * * * *"), JobSchedule.Cron("*/5  * * * *"));

    [Fact]
    public void Default_cannot_be_evaluated() =>
        Assert.Throws<InvalidOperationException>(
            () => default(JobSchedule).GetNextOccurrence(Utc("2026-01-01T00:00:00Z"), TimeZoneInfo.Utc));
}
