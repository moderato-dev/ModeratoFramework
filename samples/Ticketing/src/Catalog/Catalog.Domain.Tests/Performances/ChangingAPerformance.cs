using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;
using static Catalog.Domain.Tests.StoredPerformances;

namespace Catalog.Domain.Tests.Performances;

public sealed class ChangingAPerformance
{
    private static readonly PerformanceTitle Giselle = PerformanceTitle.Create("Giselle").AssertSuccess();
    private readonly FakeTimeProvider _time = new(Now);

    [Fact]
    public void The_title_changes_while_the_performance_is_a_draft_or_on_sale()
    {
        var draft = Draft();
        var onSale = OnSale();

        draft.Retitle(Giselle).AssertSuccess();
        onSale.Retitle(Giselle).AssertSuccess();

        Assert.Equal(("Giselle", "Giselle"), (draft.Title.Value, onSale.Title.Value));
    }

    [Fact]
    public void A_cancelled_performance_keeps_its_title()
    {
        var error = Cancelled().Retitle(Giselle).AssertFailure().Is<PerformanceErrors.Closed>();

        Assert.Equal(PerformanceState.Cancelled, error.State);
    }

    [Fact]
    public void A_draft_moves_to_other_times_respecting_the_turnaround_with_other_performances_but_not_with_itself()
    {
        var performance = Draft();
        var later = PerformanceTimes.FromStorage(Tomorrow().Start.AddMinutes(30), Tomorrow().End.AddMinutes(30));
        var itself = new ScheduledSlot(Id, Tomorrow());

        performance.Reschedule(later, Hall(), [itself], _time).AssertSuccess();

        Assert.Equal(later, performance.Times);
    }

    [Fact]
    public void A_draft_cannot_move_onto_another_performance()
    {
        var other = Slot(Tomorrow().End.AddHours(1), Tomorrow().End.AddHours(3));
        var later = PerformanceTimes.FromStorage(Tomorrow().Start.AddHours(1), Tomorrow().End.AddHours(1));

        Draft().Reschedule(later, Hall(), [other], _time).AssertFailure().Is<PerformanceErrors.Overlaps>();
    }

    [Fact]
    public void A_draft_cannot_move_into_the_past()
    {
        var past = PerformanceTimes.FromStorage(Now.AddHours(-2), Now.AddHours(-1));

        Draft().Reschedule(past, Hall(), [], _time).AssertFailure().Is<PerformanceErrors.StartNotInFuture>();
    }

    [Fact]
    public void The_times_cannot_change_once_tickets_are_on_sale()
    {
        var performance = OnSale();
        var later = PerformanceTimes.FromStorage(Tomorrow().Start.AddDays(1), Tomorrow().End.AddDays(1));

        var error = performance.Reschedule(later, Hall(), [], _time).AssertFailure().Is<PerformanceErrors.NotDraft>();

        Assert.Equal(PerformanceState.OnSale, error.State);
        Assert.Equal(Tomorrow(), performance.Times);
    }
}
