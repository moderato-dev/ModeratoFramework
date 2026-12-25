using System.Net;
using Catalog.Application.Contracts.Performances;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.Orders;
using Reservations.IntegrationTests.Fixtures;
using Reservations.Module;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class FindOrdersOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private const string Route = "/api/reservations/orders";

    [Fact]
    public async Task The_back_office_finds_a_performances_orders_by_state_newest_first_in_pages()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var first = await customer.PlaceAsync(performanceId, "S1");
        api.Time.Advance(TimeSpan.FromSeconds(1));
        var second = await customer.PlaceAsync(performanceId, "S2");
        api.Time.Advance(TimeSpan.FromSeconds(1));
        var third = await customer.PlaceAsync(performanceId, "S3");
        await customer.CheckedOutAsync(third.OrderId);
        using var backOffice = api.BackOffice();

        using var pending = await backOffice.QueryAsync(
            Route,
            new FindOrdersQuery { PerformanceId = performanceId, State = OrderState.Pending, PageSize = 1 });
        using var all = await backOffice.QueryAsync(Route, new FindOrdersQuery { PerformanceId = performanceId });

        var page = await pending.ReadAsync<PagedResult<OrderListItem>>();
        Assert.Equal((2L, 2), (page.TotalItems, page.TotalPages));
        Assert.Equal(second.OrderId, Assert.Single(page.Items).OrderId);
        Assert.Equal(
            [third.OrderId, second.OrderId, first.OrderId],
            (await all.ReadAsync<PagedResult<OrderListItem>>()).Items.Select(item => item.OrderId));
    }

    [Fact]
    public async Task Each_order_names_its_performance()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        await customer.PlaceAsync(performanceId, "S1");

        using var response = await customer.QueryAsync(Route, new FindOrdersQuery { PerformanceId = performanceId });

        Assert.Equal(
            "Swan Lake",
            Assert.Single((await response.ReadAsync<PagedResult<OrderListItem>>()).Items).PerformanceTitle);
    }

    [Fact]
    public async Task Readers_find_orders_but_never_another_tenants()
    {
        var globexShow = await api.OnSaleAsync(tenant: ReservationsApi.Globex);
        using var globexCustomer = api.Customer("customer-1", ReservationsApi.Globex);
        await globexCustomer.PlaceAsync(globexShow, "S1");
        using var reader = api.Reader();

        using var response = await reader.QueryAsync(Route, new FindOrdersQuery { PerformanceId = globexShow });

        Assert.Empty((await response.ReadAsync<PagedResult<OrderListItem>>()).Items);
    }

    [Fact]
    public async Task When_the_store_fails_the_caller_gets_a_generic_500_with_a_trace_id_and_no_details()
    {
        await using var failing = await ModuleHostBuilder.For<ReservationsModule>()
            .WithConnectionString(ReservationsNames.ConnectionStringName, api.Database.ConnectionString)
            .WithTenants(ReservationsApi.Acme)
            .ConfigureServices(services => services
                .AddSingleton(api.Catalog)
                .AddScoped<ICatalogPerformances, ScriptedCatalogPerformances>())
            .ReplaceService<IOrderReadStore>(new FailingOrderReadStore())
            .StartAsync(TestContext.Current.CancellationToken);
        using var reader = failing.CreateClientAs(
            user => user.WithId("reader").InTenant(ReservationsApi.Acme).WithPermissions("reservations.read"));

        using var response = await reader.QueryAsync(Route, new FindOrdersQuery());

        var problem = await response.AssertProblemAsync(HttpStatusCode.InternalServerError);
        Assert.NotNull(problem.GetTraceId());
        Assert.DoesNotContain(
            FailingOrderReadStore.Secret,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    private sealed class FailingOrderReadStore : IOrderReadStore
    {
        public const string Secret = "Server=orders-db;Password=hunter2";

        public Task<PagedResult<OrderListItem>> FindAsync(FindOrdersQuery query, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(Secret);
    }

    [Fact]
    public async Task Customers_find_their_own_orders_only_whoever_they_ask_for()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer("customer-1");
        using var other = api.Customer("customer-2");
        var mine = await customer.PlaceAsync(performanceId, "S1");
        await other.PlaceAsync(performanceId, "S2");

        using var everyone = await customer.QueryAsync(Route, new FindOrdersQuery { PerformanceId = performanceId });
        using var asOther = await customer.QueryAsync(
            Route,
            new FindOrdersQuery { PerformanceId = performanceId, CustomerId = "customer-2" });

        Assert.Equal(
            mine.OrderId,
            Assert.Single((await everyone.ReadAsync<PagedResult<OrderListItem>>()).Items).OrderId);
        Assert.Equal(
            mine.OrderId,
            Assert.Single((await asOther.ReadAsync<PagedResult<OrderListItem>>()).Items).OrderId);
    }

    [Fact]
    public async Task Without_a_user_it_is_unauthorized()
    {
        using var anonymous = api.CreateAnonymousClient();

        using var unauthorized = await anonymous.QueryAsync(Route, new FindOrdersQuery());

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }
}
