using Catalog.Domain.Performances.Events;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;
using static Catalog.Domain.Tests.StoredPerformances;

namespace Catalog.Domain.Tests.Performances;

public sealed class CancellingAPerformance
{
    private readonly FakeTimeProvider _time = new(Now);

    [Fact]
    public void A_performance_on_sale_can_be_cancelled_until_it_starts()
    {
        var performance = OnSale();
        _time.SetUtcNow(Tomorrow().Start.AddTicks(-1));

        performance.Cancel(_time).AssertSuccess();

        Assert.Equal(PerformanceState.Cancelled, performance.State);
    }

    [Fact]
    public void Cancelling_raises_PerformanceCancelled_saying_whether_tickets_were_on_sale()
    {
        var onSale = OnSale();
        var draft = Draft();

        onSale.Cancel(_time).AssertSuccess();
        draft.Cancel(_time).AssertSuccess();

        var cancelled = onSale.AssertRaised<PerformanceCancelled>();
        Assert.Equal(
            (Id, StoredHalls.Id, Now, true),
            (cancelled.PerformanceId, cancelled.HallId, cancelled.CancelledAt, cancelled.IsCancelledWhileOnSale));
        Assert.False(draft.AssertRaised<PerformanceCancelled>().IsCancelledWhileOnSale);
    }

    [Fact]
    public void A_performance_cannot_be_cancelled_once_it_has_started()
    {
        var performance = OnSale();
        _time.SetUtcNow(Tomorrow().Start);

        performance.Cancel(_time).AssertFailure().Is<PerformanceErrors.StartNotInFuture>();
        Assert.Equal(PerformanceState.OnSale, performance.State);
    }

    [Fact]
    public void A_cancelled_or_completed_performance_cannot_be_cancelled()
    {
        Assert.Equal(
            PerformanceState.Cancelled,
            Cancelled().Cancel(_time).AssertFailure().Is<PerformanceErrors.Closed>().State);
        Assert.Equal(
            PerformanceState.Completed,
            Completed().Cancel(_time).AssertFailure().Is<PerformanceErrors.Closed>().State);
    }
}
