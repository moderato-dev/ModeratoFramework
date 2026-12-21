using Moderato.Jobs.Abstractions;
using Reservations.Application.Seatings.Jobs;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Flows;

/// <summary>
/// Every 5 minutes, per tenant, the price level follows occupancy: new holds pay the new prices, existing orders keep
/// theirs.
/// </summary>
[Trait("Category", "slow")]
public sealed class PriceLevelsFollowDemand(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void The_recalculation_runs_every_5_minutes_for_every_tenant()
    {
        var recurring = Assert.Single(api.Jobs.Recurring, job => job.JobName == RecalculatePriceLevelsJob.Name);

        Assert.Equal(
            (JobSchedule.Every(TimeSpan.FromMinutes(5)).Expression, "Europe/Brussels", RecurringScope.PerTenant),
            (recurring.Cron, recurring.TimeZoneId, recurring.Scope));
    }

    [Fact]
    public async Task At_60_percent_occupancy_new_holds_pay_15_percent_more_and_the_existing_order_keeps_its_prices()
    {
        var performanceId = await api.OnSaleAsync(seats: 10);
        using var early = api.Customer("early");
        var first = await early.PlaceAsync(performanceId, "S1", "S2", "S3", "S4", "S5", "S6");

        await api.Jobs.AdvanceAsync(TimeSpan.FromMinutes(5), api.Time.Advance, Cancellation);
        using var late = api.Customer("late");
        var seatMap = await late.GetSeatMapAsync(performanceId);
        var second = await late.PlaceAsync(performanceId, "S7");

        Assert.Equal(
            (PriceLevel.High, 2875),
            (seatMap.PriceLevel, seatMap.Prices.Single(price => price.TicketType == TicketType.Adult).PriceInCents));
        var secondOrder = await late.GetOrderAsync(second.OrderId);
        Assert.Equal(
            (PriceLevel.High, 2875),
            (secondOrder.PriceLevel, Assert.Single(secondOrder.Lines).UnitPriceInCents));
        var firstOrder = await early.GetOrderAsync(first.OrderId);
        Assert.Equal(PriceLevel.Normal, firstOrder.PriceLevel);
        Assert.All(firstOrder.Lines, line => Assert.Equal(2500, line.UnitPriceInCents));
        Assert.Empty(api.Jobs.Dead);
    }
}
