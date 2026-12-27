using System.Net;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class CancelOrderOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Route(OrderId orderId) => $"/api/reservations/orders/{orderId}/cancel";

    [Fact]
    public async Task The_customer_cancels_and_the_seats_are_released_once_the_event_is_relayed()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");

        using var first = await customer.SendAsync(HttpMethod.Post, Route(placed.OrderId));
        using var again = await customer.SendAsync(HttpMethod.Post, Route(placed.OrderId));
        var pending = await ReservationsTables.ReadOutboxAsync(
            api.Database.ConnectionString,
            placed.OrderId.ToString());
        await api.RelayAsync(Cancellation);

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.NoContent);
        // cancelling twice: one event
        Assert.Single(pending, row => row.Type == OrderCancelledIntegrationEvent.MessageType);
        var order = await customer.GetOrderAsync(placed.OrderId);
        Assert.Equal((OrderState.Cancelled, CancellationReason.ByCustomer), (order.State, order.CancellationReason));
        Assert.Equal(SeatState.Free, (await customer.GetSeatMapAsync(performanceId)).StateOf("S1"));
    }

    [Fact]
    public async Task The_back_office_cancels_any_order_but_another_customer_does_not_find_it()
    {
        var performanceId = await api.OnSaleAsync();
        using var owner = api.Customer("owner");
        var placed = await owner.PlaceAsync(performanceId, "S3");
        using var other = api.Customer("intruder");
        using var backOffice = api.BackOffice();

        using var asOther = await other.SendAsync(HttpMethod.Post, Route(placed.OrderId));
        using var asBackOffice = await backOffice.SendAsync(HttpMethod.Post, Route(placed.OrderId));

        await asOther.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
        await asBackOffice.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(CancellationReason.ByBackOffice, (await owner.GetOrderAsync(placed.OrderId)).CancellationReason);
    }

    [Fact]
    public async Task An_expired_order_cannot_be_cancelled_in_Dutch_too()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        customer.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl");
        var placed = await customer.PlaceAsync(performanceId, "S4");
        await api.RelayAsync(Cancellation);
        await api.Jobs.AdvanceAsync(TimeSpan.FromMinutes(16), api.Time.Advance, Cancellation);

        using var response = await customer.SendAsync(HttpMethod.Post, Route(placed.OrderId));

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "orders.not-cancellable");
        Assert.Equal("expired", problem.GetParameter<string>("state"));
        Assert.Equal("De bestelling is vervallen.", problem.Detail);
    }

    [Fact]
    public async Task Readers_are_forbidden_and_without_a_user_it_is_unauthorized()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S5");
        using var reader = api.Reader();
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await reader.SendAsync(HttpMethod.Post, Route(placed.OrderId));
        using var unauthorized = await anonymous.SendAsync(HttpMethod.Post, Route(placed.OrderId));

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
}
