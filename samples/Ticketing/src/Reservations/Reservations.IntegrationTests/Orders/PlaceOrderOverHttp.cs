using System.Net;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;
using CatalogState = Catalog.Domain.Shared.Performances.PerformanceState;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class PlaceOrderOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private const string Route = "/api/reservations/orders";

    [Fact]
    public async Task Holding_free_seats_creates_a_pending_order_at_todays_prices_for_15_minutes()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var now = api.Time.GetUtcNow();

        using var response = await customer.HoldAsync(performanceId, "S1", "S2");

        await response.AssertStatusAsync(HttpStatusCode.Created);
        var placed = await response.ReadAsync<PlaceOrderResponse>();
        // CreatedAtRoute writes an absolute URI
        Assert.Equal($"/api/reservations/orders/{placed.OrderId}", response.Headers.Location?.AbsolutePath);
        Assert.Equal((5000, now.AddMinutes(15)), (placed.TotalInCents, placed.ExpiresAt));
        var order = await customer.GetOrderAsync(placed.OrderId);
        Assert.Equal((OrderState.Pending, 2, PriceLevel.Normal), (order.State, order.Lines.Count, order.PriceLevel));
        Assert.Equal(SeatState.Held, (await customer.GetSeatMapAsync(performanceId)).StateOf("S1"));
    }

    [Fact]
    public async Task The_new_order_waits_in_the_outbox_with_tenant_trace_and_audit_scope()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();

        var placed = await customer.PlaceAsync(performanceId, "S1");

        var row = Assert.Single(
            await ReservationsTables.ReadOutboxAsync(api.Database.ConnectionString, placed.OrderId.ToString()),
            message => message.Type == OrderPlacedIntegrationEvent.MessageType);
        Assert.Equal(ReservationsApi.Acme, row.HeaderValues["tenant-id"]);
        Assert.Contains(row.HeaderValues.Keys, key => key.Contains("trace", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(row.HeaderValues.Keys, key => key.Contains("audit", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(performanceId.Value, row.BodyJson.GetProperty("performanceId").GetGuid());
    }

    [Fact]
    public async Task Placing_is_audited_in_its_scope_with_the_new_order()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer("auditee");

        var placed = await customer.PlaceAsync(performanceId, "S1", "S2", "S3");

        var record = (await ReservationsTables.ReadOutboxAsync(
            api.Database.ConnectionString,
            $"order:{placed.OrderId.Value}"))
            .Where(row => row.Type == "reservations.audit-recorded.v1").Select(row => row.BodyJson)
            .Single(body => body.GetProperty("scopeKey").GetString() == "audit.orders.placed");
        Assert.Equal(
            ("created", "auditee"),
            (record.GetProperty("action").GetString(), record.GetProperty("userId").GetString()));
        Assert.Equal(
            ["S1", "S2", "S3"],
            record.GetProperty("changes").EnumerateArray()
                .Where(change => change.GetProperty("field").GetString() == "lines.seat")
                .Select(change => change.GetProperty("newValue").GetProperty("value").GetString())
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_seat_held_by_another_buyer_is_a_conflict_naming_the_seat_and_nothing_is_held()
    {
        var performanceId = await api.OnSaleAsync();
        using var first = api.Customer("first");
        using var second = api.Customer("second");
        await first.PlaceAsync(performanceId, "S2");

        using var response = await second.HoldAsync(performanceId, "S1", "S2");

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "seatings.seats-unavailable");
        Assert.Equal("S2", problem.GetParameter<string>("seats"));
        Assert.Equal(SeatState.Free, (await second.GetSeatMapAsync(performanceId)).StateOf("S1"));
    }

    [Fact]
    public async Task Two_buyers_holding_the_same_seat_at_once_one_wins_and_the_other_gets_a_conflict()
    {
        var performanceId = await api.OnSaleAsync();
        using var buyer = api.Customer("late-buyer");
        // the other buyer's hold commits between this request's load and save
        api.ConcurrentHolds.Before(performanceId, "S4");

        using var response = await buyer.HoldAsync(performanceId, "S4");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "concurrency.conflict");
        using var backOffice = api.BackOffice();
        using var orders = await backOffice.QueryAsync(
            Route,
            new FindOrdersQuery { PerformanceId = performanceId, CustomerId = "late-buyer" });
        Assert.Empty((await orders.ReadAsync<Moderato.Contracts.PagedResult<OrderListItem>>()).Items);
        Assert.Equal(SeatState.Held, (await buyer.GetSeatMapAsync(performanceId)).StateOf("S4"));
    }

    [Fact]
    public async Task More_than_8_seats_unknown_seats_and_a_cancelled_performance_break_the_rules_in_Dutch_too()
    {
        var performanceId = await api.OnSaleAsync(seats: 10);
        var cancelled = await api.OnSaleAsync();
        api.Catalog.Change(new(cancelled.Value), CatalogState.Cancelled); // its message has not arrived yet
        using var customer = api.Customer();
        customer.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl");

        using var tooMany = await customer.HoldAsync(
            performanceId,
            "S1",
            "S2",
            "S3",
            "S4",
            "S5",
            "S6",
            "S7",
            "S8",
            "S9");
        using var unknown = await customer.HoldAsync(performanceId, "S1", "Z9");
        using var closed = await customer.HoldAsync(cancelled, "S1");

        var tooManyProblem = await tooMany.AssertProblemAsync(
            HttpStatusCode.UnprocessableEntity,
            "seatings.too-many-seats");
        Assert.Equal(
            (9, 8),
            (tooManyProblem.GetParameter<int>("requested"), tooManyProblem.GetParameter<int>("maximum")));
        Assert.Equal("Een bestelling houdt hoogstens 8 stoelen vast; je vroeg er 9.", tooManyProblem.Detail);
        Assert.Equal(
            "Z9",
            (await unknown.AssertProblemAsync(
                HttpStatusCode.UnprocessableEntity,
                "seatings.unknown-seats")).GetParameter<string>("seats"));
        await closed.AssertProblemAsync(HttpStatusCode.Conflict, "seatings.sales-closed");
    }

    [Fact]
    public async Task No_seats_or_the_same_seat_twice_is_invalid_per_field()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();

        using var none = await customer.PostWithKeyAsync(
            Route,
            new PlaceOrderRequest { PerformanceId = performanceId, Seats = [] });
        using var twice = await customer.HoldAsync(performanceId, "S1", "S1");

        Assert.Contains("Seats", (await none.AssertValidationProblemAsync("Seats")).Errors.Keys);
        Assert.Contains("Seats", (await twice.AssertValidationProblemAsync("Seats")).Errors.Keys);
    }

    [Fact]
    public async Task A_draft_or_another_tenants_performance_cannot_be_held()
    {
        var draft = api.Draft();
        var globexShow = await api.OnSaleAsync(tenant: ReservationsApi.Globex);
        using var customer = api.Customer();

        using var ofDraft = await customer.HoldAsync(draft, "S1");
        using var otherTenant = await customer.HoldAsync(globexShow, "S1");

        await ofDraft.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "seatings.unknown");
        await otherTenant.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "seatings.unknown");
    }

    [Fact]
    public async Task The_same_idempotency_key_twice_answers_the_same_order_and_holds_once()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var key = Guid.NewGuid().ToString();

        using var first = await customer.PostWithKeyAsync(Route, ReservationsCalls.Seats(performanceId, "S5"), key);
        using var second = await customer.PostWithKeyAsync(Route, ReservationsCalls.Seats(performanceId, "S5"), key);

        await first.AssertStatusAsync(HttpStatusCode.Created);
        await second.AssertStatusAsync(HttpStatusCode.Created);
        Assert.Equal(
            (await first.ReadAsync<PlaceOrderResponse>()).OrderId,
            (await second.ReadAsync<PlaceOrderResponse>()).OrderId);
        Assert.Single(await ReservationsTables.ReadOutboxAsync(
            api.Database.ConnectionString), row => row.Type == OrderPlacedIntegrationEvent.MessageType
            && row.BodyJson.GetProperty("performanceId").GetGuid() == performanceId.Value);
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        var performanceId = await api.OnSaleAsync();
        using var reader = api.Reader();
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await reader.HoldAsync(performanceId, "S1");
        using var unauthorized = await anonymous.HoldAsync(performanceId, "S1");

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
}
