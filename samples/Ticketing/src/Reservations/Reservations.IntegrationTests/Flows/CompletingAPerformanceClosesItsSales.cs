using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Flows;

[Trait("Category", "slow")]
public sealed class CompletingAPerformanceClosesItsSales(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    [Fact]
    public async Task A_completed_performance_shows_its_sales_closed()
    {
        var performanceId = await api.OnSaleAsync(startsIn: TimeSpan.FromHours(6));

        api.Time.Advance(TimeSpan.FromHours(9));
        await api.CompletePerformanceAsync(performanceId);

        using var customer = api.Customer();
        Assert.Equal(
            (SalesClosedReason?)SalesClosedReason.Completed,
            (await customer.GetSeatMapAsync(performanceId)).ClosedReason);
    }
}
