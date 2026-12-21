using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Contracts;
using Moderato.Testing;
using static Catalog.Domain.Tests.StoredPerformances;

namespace Catalog.Domain.Tests.Performances;

public sealed class SchedulingAPerformance
{
    private static readonly FakeTimeProvider Time = new(Now);
    private static readonly PerformanceTitle SwanLake = PerformanceTitle.Create("Swan Lake").AssertSuccess();

    [Fact]
    public void A_performance_is_scheduled_in_a_hall_as_a_draft_without_prices()
    {
        var performance = Performance.Schedule(Hall(), SwanLake, Tomorrow(), [], Time).AssertSuccess();

        Assert.Equal(
            (PerformanceState.Draft, StoredHalls.Id, 0L),
            (performance.State, performance.HallId, performance.Version));
        Assert.Empty(performance.PriceList.Prices);
        Assert.Equal(Tomorrow(), performance.Times);
    }

    [Fact]
    public void A_performance_ends_after_it_starts()
    {
        PerformanceTimes.Create(Now.AddHours(2), Now.AddHours(2)).AssertFailure().Is<PerformanceErrors.InvalidTimes>();
        PerformanceTimes.Create(Now.AddHours(2), Now.AddHours(1)).AssertFailure().Is<PerformanceErrors.InvalidTimes>();
    }

    [Fact]
    public void Times_are_kept_in_UTC()
    {
        var brussels = new DateTimeOffset(2026, 12, 12, 20, 0, 0, TimeSpan.FromHours(1));

        var times = PerformanceTimes.Create(brussels, brussels.AddHours(2)).AssertSuccess();

        Assert.Equal((TimeSpan.Zero, brussels), (times.Start.Offset, times.Start));
    }

    [Theory]
    [InlineData(null, PerformanceTitleProblem.Empty)]
    [InlineData(" ", PerformanceTitleProblem.Empty)]
    [InlineData("201", PerformanceTitleProblem.TooLong)]
    public void A_title_is_required_and_at_most_200_characters(string? title, PerformanceTitleProblem problem)
    {
        var value = title == "201" ? new string('x', StringLengths.Name + 1) : title;

        Assert.Equal(
            problem,
            PerformanceTitle.Create(value).AssertFailure().Is<PerformanceErrors.InvalidTitle>().Reason);
    }

    [Fact]
    public void A_performance_cannot_be_scheduled_to_start_in_the_past()
    {
        var past = PerformanceTimes.FromStorage(Now.AddMinutes(-1), Now.AddHours(2));

        Performance.Schedule(Hall(), SwanLake, past, [], Time).AssertFailure().Is<PerformanceErrors.StartNotInFuture>();
    }

    [Fact]
    public void Two_performances_in_the_same_hall_cannot_overlap()
    {
        var other = Slot(Tomorrow().Start.AddHours(1), Tomorrow().End.AddHours(1));

        var error = Performance.Schedule(
            Hall(),
            SwanLake,
            Tomorrow(),
            [other],
            Time).AssertFailure().Is<PerformanceErrors.Overlaps>();

        Assert.Equal((other.PerformanceId, 60), (error.OtherPerformanceId, error.TurnaroundMinutes));
    }

    [Fact]
    public void A_performance_starts_at_least_60_minutes_after_the_previous_one_ends()
    {
        var previous = Slot(Tomorrow().Start.AddHours(-3), Tomorrow().Start.AddMinutes(-59));

        Performance.Schedule(
            Hall(),
            SwanLake,
            Tomorrow(),
            [previous],
            Time).AssertFailure().Is<PerformanceErrors.Overlaps>();
    }

    [Fact]
    public void A_performance_ends_at_least_60_minutes_before_the_next_one_starts()
    {
        var next = Slot(Tomorrow().End.AddMinutes(59), Tomorrow().End.AddHours(3));

        Performance.Schedule(
            Hall(),
            SwanLake,
            Tomorrow(),
            [next],
            Time).AssertFailure().Is<PerformanceErrors.Overlaps>();
    }

    [Fact]
    public void Exactly_60_minutes_of_turnaround_is_enough()
    {
        var previous = Slot(Tomorrow().Start.AddHours(-3), Tomorrow().Start.AddMinutes(-60));
        var next = Slot(Tomorrow().End.AddMinutes(60), Tomorrow().End.AddHours(3));

        Performance.Schedule(Hall(), SwanLake, Tomorrow(), [previous, next], Time).AssertSuccess();
    }
}
