using Catalog.Domain.Performances.Events;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;
using static Catalog.Domain.Tests.StoredPerformances;

namespace Catalog.Domain.Tests.Performances;

public sealed class CompletingAPerformance
{
    private readonly FakeTimeProvider _time = new(Now);

    [Fact]
    public void A_performance_on_sale_is_completed_once_it_has_ended()
    {
        var performance = OnSale();
        _time.SetUtcNow(Tomorrow().End);

        performance.Complete(_time).AssertSuccess();

        Assert.Equal(PerformanceState.Completed, performance.State);
        var completed = performance.AssertRaised<PerformanceCompleted>();
        Assert.Equal(
            (Id, StoredHalls.Id, Tomorrow().End),
            (completed.PerformanceId, completed.HallId, completed.CompletedAt));
    }

    [Fact]
    public void A_performance_cannot_be_completed_before_it_ends()
    {
        var performance = OnSale();
        _time.SetUtcNow(Tomorrow().End.AddTicks(-1));

        performance.Complete(_time).AssertFailure().Is<PerformanceErrors.NotEnded>();
        performance.AssertNoEventsRaised();
    }

    [Fact]
    public void Only_a_performance_on_sale_is_completed()
    {
        _time.SetUtcNow(Tomorrow().End.AddDays(1));

        Assert.Equal(
            PerformanceState.Draft,
            Draft().Complete(_time).AssertFailure().Is<PerformanceErrors.NotOnSale>().State);
        Assert.Equal(
            PerformanceState.Cancelled,
            Cancelled().Complete(_time).AssertFailure().Is<PerformanceErrors.NotOnSale>().State);
    }
}
