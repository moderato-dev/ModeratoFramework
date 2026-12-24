using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Ticketing.FlowTests.Fixtures;
using Ticketing.Host;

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
        var before = await api.SignInAsync(Buyer("restart"));
        using var buyer = Client(before);
        var orderId = await buyer.HoldAsync(performanceId, "S1");

        await using var restarted = api.RestartedHost();
        var after = await api.SignInAsync(Buyer("restart"), restarted);

        Assert.Equal(before, after);
        using var sameBuyer = Client(after);
        Assert.Equal(OrderState.Pending, (await sameBuyer.OrderAsync(orderId)).State);
    }

    [Fact]
    public async Task A_buyer_who_lost_every_role_loses_the_unpaid_orders_and_keeps_the_paid_one()
    {
        var performanceId = await api.OnSaleAsync();
        var userId = await api.SignInAsync(Buyer("revoked"));
        using var buyer = Client(userId);
        var paid = await buyer.HoldAsync(performanceId, "S1");
        using var notified = await api.PspNotifiesAsync(await api.CheckOutAsync(buyer, paid));
        await api.SettleAsync(async () => (await buyer.OrderAsync(paid)).State == OrderState.Paid, Cancellation);
        var held = await buyer.HoldAsync(performanceId, "S2");
        var checkedOut = await buyer.HoldAsync(performanceId, "S3");
        await api.CheckOutAsync(buyer, checkedOut);

        await GiveRolesAsync(userId);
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
        var userId = await api.SignInAsync(Buyer("promoted"));
        using var buyer = Client(userId);
        var orderId = await buyer.HoldAsync(performanceId, "S1");
        await api.SettleAsync(() => Task.FromResult(true), Cancellation);

        await GiveRolesAsync(userId, AppRoles.Admin);
        Assert.NotEqual(0, await api.RelayAsync(Cancellation));
        await api.PassAsync(TimeSpan.FromSeconds(1), Cancellation);

        Assert.Equal(OrderState.Pending, (await buyer.OrderAsync(orderId)).State);
    }

    [Fact]
    public async Task A_sign_in_is_a_security_event_that_only_the_own_tenant_finds()
    {
        var userId = await api.SignInAsync(Buyer("audited"));
        using var auditor = api.Client(TicketingApi.Acme, "auditor@acme", "identity.audit.read-security");
        using var globexAuditor = api.Client(TicketingApi.Globex, "auditor@globex", "identity.audit.read-security");

        await api.SettleAsync(async () => await SignInsAsync(auditor, userId) == 1, Cancellation);

        Assert.Equal(1, await SignInsAsync(auditor, userId));
        Assert.Equal(0, await SignInsAsync(globexAuditor, userId));
    }

    private static async Task<int> SignInsAsync(HttpClient client, string userId)
    {
        using var response = await client.QueryAsync(
            "/api/moderato/audit/records",
            new { module = "identity", entityType = "user", entityId = userId, category = "security", pageSize = 100 });
        await response.AssertStatusAsync(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return page.GetProperty("items").EnumerateArray().Count(
            record => record.GetProperty("scopeKey").GetString() == "audit.security.signed-in");
    }

    private HttpClient Client(string userId) =>
        api.Client(TicketingApi.Acme, userId, ReservationsPermissions.OrdersPlace);

    private async Task GiveRolesAsync(string userId, params string[] roles)
    {
        await using var scope = api.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TicketingApi.Acme, null));
        await scope.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(
            AppUserId.Parse(userId, null),
            roles,
            Cancellation);
    }

    private static FakeOidcUser Buyer(string id) => new(id, $"Buyer {id}")
    {
        Tenant = "acme-events",
        TenantId = Guid.Parse(TicketingApi.Acme),
    };
}
