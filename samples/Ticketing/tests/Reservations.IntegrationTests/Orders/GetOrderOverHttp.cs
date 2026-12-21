using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Testing.Integration;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class GetOrderOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static string Route(OrderId orderId) => $"/api/reservations/orders/{orderId}";

    [Fact]
    public async Task The_customer_reads_their_order_with_lines_and_totals()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer("reading-customer");
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");

        var order = await customer.GetOrderAsync(placed.OrderId);

        Assert.Equal(
            (performanceId, OrderState.Pending, 5000, 5000, "EUR"),
            (order.PerformanceId, order.State, order.SubtotalInCents, order.TotalInCents, order.Currency));
        Assert.Equal(["S1", "S2"], order.Lines.Select(line => line.Seat));
        Assert.All(
            order.Lines,
            line => Assert.Equal(
                (TicketType.Adult, 2500, "Stalls"),
                (line.TicketType, line.UnitPriceInCents, line.Zone)));
        Assert.Null(order.Discount);
    }

    [Fact]
    public async Task The_back_office_and_readers_read_any_order_but_another_customer_does_not_find_it()
    {
        var performanceId = await api.OnSaleAsync();
        using var owner = api.Customer("owner");
        var placed = await owner.PlaceAsync(performanceId, "S3");
        using var backOffice = api.BackOffice();
        using var reader = api.Reader();
        using var other = api.Customer("someone-else");

        using var asBackOffice = await backOffice.SendAsync(HttpMethod.Get, Route(placed.OrderId));
        using var asReader = await reader.SendAsync(HttpMethod.Get, Route(placed.OrderId));
        using var asOther = await other.SendAsync(HttpMethod.Get, Route(placed.OrderId));

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (asBackOffice.StatusCode, asReader.StatusCode));
        await asOther.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
    }

    [Theory]
    [InlineData("owner-in-a-job", true)]
    [InlineData("stranger-in-a-job", false)]
    public async Task A_message_or_job_finds_the_order_as_the_same_user_over_http_does(string userId, bool isFound)
    {
        var performanceId = await api.OnSaleAsync();
        using var owner = api.Customer("owner-in-a-job");
        var placed = await owner.PlaceAsync(performanceId, "S5");
        using var caller = api.Customer(userId);
        using var overHttp = await caller.SendAsync(HttpMethod.Get, Route(placed.OrderId));

        await using var scope = api.TenantScope();
        using var restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(new Dictionary<string, string> { [ContextHeaders.UserId] = userId }, scope.ServiceProvider);
        var inAJob = await scope.ServiceProvider.GetRequiredService<GetOrderHandler>().HandleAsync(
            placed.OrderId,
            TestContext.Current.CancellationToken);

        Assert.Equal((isFound, isFound), (overHttp.StatusCode == HttpStatusCode.OK, inAJob.IsSuccess));
    }

    [Fact]
    public async Task An_unknown_order_and_another_tenants_order_do_not_exist()
    {
        var globexShow = await api.OnSaleAsync(tenant: ReservationsApi.Globex);
        using var globexCustomer = api.Customer("customer-1", ReservationsApi.Globex);
        var globexOrder = await globexCustomer.PlaceAsync(globexShow, "S1");
        using var backOffice = api.BackOffice();

        using var unknown = await backOffice.SendAsync(HttpMethod.Get, Route(OrderId.New(api.Time)));
        using var otherTenant = await backOffice.SendAsync(HttpMethod.Get, Route(globexOrder.OrderId));

        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
        await otherTenant.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
    }

    [Fact]
    public async Task The_current_ETag_answers_not_modified_and_HEAD_has_no_body()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S4");
        using var first = await customer.SendAsync(HttpMethod.Get, Route(placed.OrderId));
        var etag = first.AssertETag();

        using var again = await customer.SendAsync(
            HttpMethod.Get,
            Route(placed.OrderId),
            configure: request => request.WithIfNoneMatch(etag));
        using var head = await customer.SendAsync(HttpMethod.Head, Route(placed.OrderId));

        Assert.Equal((HttpStatusCode.NotModified, HttpStatusCode.OK), (again.StatusCode, head.StatusCode));
        Assert.Empty(await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Without_a_reservations_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S5");
        using var marketing = api.Marketing();
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await marketing.SendAsync(HttpMethod.Get, Route(placed.OrderId));
        using var unauthorized = await anonymous.SendAsync(HttpMethod.Get, Route(placed.OrderId));

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
}
