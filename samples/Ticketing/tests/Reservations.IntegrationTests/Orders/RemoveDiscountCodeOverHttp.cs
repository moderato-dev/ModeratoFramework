using System.Net;
using Reservations.Domain.Shared.Orders;
using Reservations.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class RemoveDiscountCodeOverHttp(ReservationsApi api) : IClassFixture<ReservationsApi>
{
    private static string Route(OrderId orderId) => $"/reservations/orders/{orderId}/discount-code";

    [Fact]
    public async Task Removing_the_code_restores_the_full_price_and_removing_it_again_changes_nothing()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("GONE"));
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1");
        using var applied = await customer.ApplyCodeAsync(placed.OrderId, code.Code);

        using var first = await customer.SendAsync(HttpMethod.Delete, Route(placed.OrderId));
        using var second = await customer.SendAsync(HttpMethod.Delete, Route(placed.OrderId));

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        await second.AssertStatusAsync(HttpStatusCode.NoContent);
        var order = await customer.GetOrderAsync(placed.OrderId);
        Assert.Equal((2500, (string?)null), (order.TotalInCents, order.Discount?.Code));
    }

    [Fact]
    public async Task An_order_awaiting_payment_keeps_its_code()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S2");
        await customer.CheckedOutAsync(placed.OrderId);

        using var response = await customer.SendAsync(HttpMethod.Delete, Route(placed.OrderId));

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "orders.not-pending");
        Assert.Equal("awaiting-payment", problem.GetParameter<string>("state"));
    }

    [Fact]
    public async Task Another_customers_order_does_not_exist_and_without_a_user_it_is_unauthorized()
    {
        var performanceId = await api.OnSaleAsync();
        using var owner = api.Customer("owner");
        var placed = await owner.PlaceAsync(performanceId, "S3");
        using var other = api.Customer("intruder");
        using var anonymous = api.CreateAnonymousClient();

        using var asOther = await other.SendAsync(HttpMethod.Delete, Route(placed.OrderId));
        using var unauthorized = await anonymous.SendAsync(HttpMethod.Delete, Route(placed.OrderId));

        await asOther.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }
}
