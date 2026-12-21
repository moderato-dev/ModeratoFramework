using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Flows;

/// <summary>
/// Catalog completes a performance that ended (its daily job) → Reservations takes no more holds for it.
/// </summary>
[Trait("Category", "slow")]
public sealed class CompletingAPerformanceClosesItsSales(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_completed_performance_shows_its_sales_closed()
    {
        var performanceId = await api.OnSaleAsync(startsIn: TimeSpan.FromHours(6));

        await api.Jobs.AdvanceAsync(TimeSpan.FromDays(2), api.Time.Advance, Cancellation);
        await api.RelayAsync(Cancellation);

        using var customer = api.Customer();
        Assert.Equal(
            (SalesClosedReason?)SalesClosedReason.Completed,
            (await customer.GetSeatMapAsync(performanceId)).ClosedReason);
        Assert.Empty(api.Jobs.Dead);
    }
}
