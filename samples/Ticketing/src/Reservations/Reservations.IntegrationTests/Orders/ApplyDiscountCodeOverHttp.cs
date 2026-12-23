using System.Net;
using Moderato.Testing.Integration;
using Reservations.Domain.Shared.Orders;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class ApplyDiscountCodeOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    [Fact]
    public async Task A_valid_code_discounts_a_pending_order_whatever_its_case()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("SPRING"), percentage: 20);
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");

        using var response = await customer.ApplyCodeAsync(placed.OrderId, ReservationsCalls.LowerCase(code.Code));

        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        var order = await customer.GetOrderAsync(placed.OrderId);
        Assert.Equal(
            (DiscountKind.Code, code.Code, 20, 1000),
            (order.Discount!.Kind, order.Discount.Code, order.Discount.Percentage, order.Discount.AmountInCents));
        Assert.Equal(4000, order.TotalInCents);
    }

    [Fact]
    public async Task A_code_below_the_group_discount_leaves_the_group_discount_in_place()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("SMALL"), percentage: 5);
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2", "S3", "S4");

        using var response = await customer.ApplyCodeAsync(placed.OrderId, code.Code);

        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        var order = await customer.GetOrderAsync(placed.OrderId);
        Assert.Equal(
            (DiscountKind.Group, 10, 9000),
            (order.Discount!.Kind, order.Discount.Percentage, order.TotalInCents));
    }

    [Fact]
    public async Task An_unknown_code_a_code_for_another_performance_and_a_lapsed_hold_break_the_rules()
    {
        var performanceId = await api.OnSaleAsync();
        var otherShow = await api.OnSaleAsync();
        var elsewhere = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("ELSEWHERE"), performanceId: otherShow);
        var valid = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("LATE"));
        using var customer = api.Customer();
        customer.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl");
        var placed = await customer.PlaceAsync(performanceId, "S1");

        using var unknown = await customer.ApplyCodeAsync(placed.OrderId, "NO-SUCH-CODE");
        using var otherPerformance = await customer.ApplyCodeAsync(placed.OrderId, elsewhere.Code);
        api.Time.Advance(TimeSpan.FromMinutes(16));
        using var lapsed = await customer.ApplyCodeAsync(placed.OrderId, valid.Code);

        Assert.Equal(
            "NO-SUCH-CODE",
            (await unknown.AssertProblemAsync(
                HttpStatusCode.UnprocessableEntity,
                "discount-codes.unknown")).GetParameter<string>("enteredCode"));
        var problem = await otherPerformance.AssertProblemAsync(
            HttpStatusCode.UnprocessableEntity,
            "discount-codes.not-applicable");
        Assert.Equal("otherPerformance", problem.GetParameter<string>("reason"));
        await lapsed.AssertProblemAsync(HttpStatusCode.Conflict, "orders.hold-expired");
    }

    [Fact]
    public async Task Another_customers_order_and_another_tenants_order_do_not_exist()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("MINE"));
        using var owner = api.Customer("owner");
        var placed = await owner.PlaceAsync(performanceId, "S1");
        using var other = api.Customer("intruder");
        using var globex = api.Customer("owner", ReservationsApi.Globex);

        using var asOther = await other.ApplyCodeAsync(placed.OrderId, code.Code);
        using var asGlobex = await globex.ApplyCodeAsync(placed.OrderId, code.Code);

        await asOther.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
        await asGlobex.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
    }

    [Fact]
    public async Task Without_a_code_the_request_is_invalid_and_readers_are_forbidden()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1");
        using var reader = api.Reader();

        using var invalid = await customer.ApplyCodeAsync(placed.OrderId, "");
        using var forbidden = await reader.ApplyCodeAsync(placed.OrderId, "ANY");

        await invalid.AssertValidationProblemAsync("Code");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}
