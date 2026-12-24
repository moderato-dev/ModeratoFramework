using Moderato.Testing.Integration;
using Reservations.Application.Contracts;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Ticketing.FlowTests.Fixtures;

namespace Ticketing.FlowTests.Flows;

[Trait("Category", "slow")]
public sealed class RememberingAppUsers(
    SignInTicketingApi api
) : IClassFixture<SignInTicketingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_buyer_who_signs_in_again_after_a_restart_still_has_the_own_orders()
    {
        var performanceId = await api.OnSaleAsync();
        var before = await api.SignInAsync(Buyer("restart", "viewer"));
        using var buyer = Client(before);
        var orderId = await buyer.HoldAsync(performanceId, "S1");

        await using var restarted = api.RestartedHost();
        var after = await api.SignInAsync(Buyer("restart", "viewer"), restarted);

        Assert.Equal(before, after);
        using var sameBuyer = Client(after);
        Assert.Equal(OrderState.Pending, (await sameBuyer.OrderAsync(orderId)).State);
    }

    [Fact]
    public async Task A_buyer_who_lost_every_role_loses_the_unpaid_orders_and_keeps_the_paid_one()
    {
        var performanceId = await api.OnSaleAsync();
        var userId = await api.SignInAsync(Buyer("revoked", "viewer"));
        using var buyer = Client(userId);
        var paid = await buyer.HoldAsync(performanceId, "S1");
        using var notified = await api.PspNotifiesAsync(await api.CheckOutAsync(buyer, paid));
        await api.SettleAsync(async () => (await buyer.OrderAsync(paid)).State == OrderState.Paid, Cancellation);
        var held = await buyer.HoldAsync(performanceId, "S2");
        var checkedOut = await buyer.HoldAsync(performanceId, "S3");
        await api.CheckOutAsync(buyer, checkedOut);

        Assert.Equal(userId, await api.SignInAsync(Buyer("revoked")));
        await api.SettleAsync(async () =>
            await buyer.SeatAsync(performanceId, "S2") == SeatState.Free
            && await buyer.SeatAsync(performanceId, "S3") == SeatState.Free, Cancellation);

        foreach (var orderId in new[] { held, checkedOut })
        {
            var order = await buyer.OrderAsync(orderId);
            Assert.Equal(
                (OrderState.Cancelled, CancellationReason.AccessLost),
                (order.State, order.CancellationReason));
        }

        Assert.Equal(OrderState.Paid, (await buyer.OrderAsync(paid)).State);
    }

    [Fact]
    public async Task A_buyer_with_another_role_keeps_the_held_seats()
    {
        var performanceId = await api.OnSaleAsync();
        var userId = await api.SignInAsync(Buyer("promoted", "viewer"));
        using var buyer = Client(userId);
        var orderId = await buyer.HoldAsync(performanceId, "S1");
        await api.SettleAsync(() => Task.FromResult(true), Cancellation);

        await api.SignInAsync(Buyer("promoted", "admin"));
        Assert.NotEqual(0, await api.RelayAsync(Cancellation));
        await api.PassAsync(TimeSpan.FromSeconds(1), Cancellation);

        Assert.Equal(OrderState.Pending, (await buyer.OrderAsync(orderId)).State);
    }

    private HttpClient Client(string userId) =>
        api.Client(TicketingApi.Acme, userId, ReservationsPermissions.OrdersPlace);

    private static FakeOidcUser Buyer(string id, params string[] roles) => new(id, $"Buyer {id}")
    {
        Tenant = "acme-events",
        TenantId = Guid.Parse(TicketingApi.Acme),
        Roles = roles,
    };
}
