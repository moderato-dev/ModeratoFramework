using Catalog.Domain.Halls;
using Catalog.Domain.Performances.Events;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Microsoft.Extensions.Time.Testing;
using Moderato.Testing;
using static Catalog.Domain.Tests.StoredPerformances;

namespace Catalog.Domain.Tests.Performances;

public sealed class PuttingAPerformanceOnSale
{
    private readonly FakeTimeProvider _time = new(Now);

    [Fact]
    public void A_draft_with_a_complete_price_list_and_a_future_start_goes_on_sale()
    {
        var performance = Draft(CompletePrices());

        performance.PutOnSale(Hall(), _time).AssertSuccess();

        Assert.Equal(PerformanceState.OnSale, performance.State);
    }

    [Fact]
    public void Going_on_sale_raises_PerformancePutOnSale_with_every_seat_of_the_hall_and_the_price_list()
    {
        var performance = Draft(CompletePrices());

        performance.PutOnSale(Hall(), _time).AssertSuccess();

        var raised = performance.AssertRaised<PerformancePutOnSale>();
        Assert.Equal((Id, StoredHalls.Id, Tomorrow()), (raised.PerformanceId, raised.HallId, raised.Times));
        Assert.Equal(8, raised.Seats.Count);
        Assert.Contains(new SeatInZone("Balcony", "C", "C2"), raised.Seats);
        Assert.Equal(CompletePrices().Prices, raised.PriceList.Prices);
    }

    [Fact]
    public void A_performance_cannot_go_on_sale_without_a_price_for_every_zone_and_ticket_type()
    {
        var performance = Draft(PricesFor(("Stalls", TicketType.Adult, 2500), ("Balcony", TicketType.Adult, 2000)));

        var error = performance.PutOnSale(Hall(), _time).AssertFailure().Is<PerformanceErrors.PriceListIncomplete>();

        Assert.Equal((6, 8), (error.Missing, error.Required));
        Assert.Equal(PerformanceState.Draft, performance.State);
        performance.AssertNoEventsRaised();
    }

    [Fact]
    public void A_performance_cannot_go_on_sale_once_it_has_started()
    {
        var performance = Draft(CompletePrices());
        _time.SetUtcNow(Tomorrow().Start);

        performance.PutOnSale(Hall(), _time).AssertFailure().Is<PerformanceErrors.StartNotInFuture>();
    }

    [Theory]
    [InlineData(PerformanceState.OnSale)]
    [InlineData(PerformanceState.Cancelled)]
    [InlineData(PerformanceState.Completed)]
    public void Only_a_draft_goes_on_sale(PerformanceState state)
    {
        var performance = state switch
        {
            PerformanceState.OnSale => OnSale(),
            PerformanceState.Cancelled => Cancelled(),
            _ => Completed(),
        };

        Assert.Equal(
            state,
            performance.PutOnSale(Hall(), _time).AssertFailure().Is<PerformanceErrors.NotDraft>().State);
    }
}
