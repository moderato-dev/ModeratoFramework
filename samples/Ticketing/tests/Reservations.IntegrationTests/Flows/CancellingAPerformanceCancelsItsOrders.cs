using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Flows;

/// <summary>
/// Catalog cancels a performance → Reservations closes its sales and cancels every open order, one job per order.
/// </summary>
[Trait("Category", "slow")]
public sealed class CancellingAPerformanceCancelsItsOrders(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pending_and_checked_out_orders_are_cancelled_their_seats_released_and_sales_closed()
    {
        var performanceId = await api.OnSaleAsync();
        using var first = api.Customer("first");
        using var second = api.Customer("second");
        var pending = await first.PlaceAsync(performanceId, "S1");
        var checkedOut = await second.PlaceAsync(performanceId, "S2", "S3");
        await second.CheckedOutAsync(checkedOut.OrderId);
        await api.RelayAsync(Cancellation);

        await api.CancelPerformanceAsync(performanceId);
        // performance cancelled → sales closed, cancel-order jobs enqueued
        await api.RelayAsync(Cancellation);
        await api.Jobs.AdvanceAsync(TimeSpan.FromSeconds(1), api.Time.Advance, Cancellation);
        await api.RelayAsync(Cancellation);                              // orders cancelled → seats released

        foreach (var (client, orderId) in new[] { (first, pending.OrderId), (second, checkedOut.OrderId) })
        {
            var order = await client.GetOrderAsync(orderId);
            Assert.Equal(
                (OrderState.Cancelled, CancellationReason.PerformanceCancelled),
                (order.State, order.CancellationReason));
        }

        var seatMap = await first.GetSeatMapAsync(performanceId);
        Assert.Equal((SalesClosedReason?)SalesClosedReason.Cancelled, seatMap.ClosedReason);
        Assert.All(seatMap.Seats, seat => Assert.Equal(SeatState.Free, seat.State));
        Assert.Empty(api.Jobs.Dead);
    }

    [Fact]
    public async Task Each_cancelled_order_tells_Payments_why()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S4");

        await api.CancelPerformanceAsync(performanceId);
        await api.RelayAsync(Cancellation);
        await api.Jobs.AdvanceAsync(TimeSpan.FromSeconds(1), api.Time.Advance, Cancellation);

        var row = Assert.Single(
            await ReservationsTables.ReadOutboxAsync(api.Database.ConnectionString, placed.OrderId.ToString()),
            message => message.Type == OrderCancelledIntegrationEvent.MessageType);
        Assert.Equal("PerformanceCancelled", row.BodyJson.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task A_cancelled_draft_never_had_a_seating_and_is_ignored()
    {
        var draft = await api.DraftAsync();

        await api.CancelPerformanceAsync(draft);
        await api.RelayAsync(Cancellation);

        Assert.Empty(await ReservationsTables.ReadOutboxAsync(api.Database.ConnectionString, draft.ToString()));
    }
}
