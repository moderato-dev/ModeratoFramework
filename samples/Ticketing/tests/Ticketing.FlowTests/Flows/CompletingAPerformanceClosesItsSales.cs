using Reservations.Domain.Shared.Seatings;
using Ticketing.FlowTests.Fixtures;

namespace Ticketing.FlowTests.Flows;

[Trait("Category", "slow")]
public sealed class CompletingAPerformanceClosesItsSales(
    TicketingApi api
) : IClassFixture<TicketingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Catalogs_daily_job_completes_a_past_performance_and_Reservations_closes_its_sales()
    {
        var performanceId = await api.OnSaleAsync(startsIn: TimeSpan.FromHours(6));
        using var buyer = api.Customer("flow-buyer-7");

        await api.PassAsync(TimeSpan.FromDays(2), Cancellation);
        await api.SettleAsync(
            async () => (await buyer.SeatMapAsync(performanceId)).ClosedReason is not null,
            Cancellation);

        Assert.Equal(
            (SalesClosedReason?)SalesClosedReason.Completed,
            (await buyer.SeatMapAsync(performanceId)).ClosedReason);
    }
}
