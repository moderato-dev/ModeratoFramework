using System.Net;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Domain.Shared.Orders;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class RequestCheckoutOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static string Route(OrderId orderId) => $"/api/reservations/orders/{orderId}/checkout";

    [Fact]
    public async Task Checkout_awaits_payment_and_asks_Payments_for_the_fixed_amount_once_even_when_repeated()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");

        using var first = await customer.CheckoutAsync(placed.OrderId);
        using var again = await customer.CheckoutAsync(placed.OrderId);

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(OrderState.AwaitingPayment, (await customer.GetOrderAsync(placed.OrderId)).State);
        var row = Assert.Single(
            await ReservationsTables.ReadOutboxAsync(api.Database.ConnectionString, placed.OrderId.ToString()),
            message => message.Type == OrderCheckoutRequestedIntegrationEvent.MessageType);
        Assert.Equal((5000, "EUR", "ada@example.com", "Ada Lovelace"), (
            row.BodyJson.GetProperty("amountInCents").GetInt32(),
            row.BodyJson.GetProperty("currency").GetString(),
            row.BodyJson.GetProperty("buyerEmail").GetString(),
            row.BodyJson.GetProperty("buyerName").GetString()));
        Assert.Equal(placed.ExpiresAt, row.BodyJson.GetProperty("expiresAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task A_free_order_is_paid_at_checkout_and_its_seats_are_sold_without_asking_Payments()
    {
        var performanceId = await api.OnSaleAsync(isFree: true);
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");

        using var first = await customer.CheckoutAsync(placed.OrderId);
        using var again = await customer.CheckoutAsync(placed.OrderId);

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.NoContent);
        var order = await customer.GetOrderAsync(placed.OrderId);
        Assert.Equal((OrderState.Paid, 0), (order.State, order.TotalInCents));
        var messages = await ReservationsTables.ReadOutboxAsync(
            api.Database.ConnectionString,
            placed.OrderId.ToString());
        Assert.Single(messages, message => message.Type == OrderPaidIntegrationEvent.MessageType);
        Assert.DoesNotContain(messages, message => message.Type == OrderCheckoutRequestedIntegrationEvent.MessageType);
    }

    [Fact]
    public async Task The_buyers_details_are_audited_without_their_values()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S3");

        await customer.CheckedOutAsync(placed.OrderId);

        var record = (await ReservationsTables.ReadOutboxAsync(
            api.Database.ConnectionString,
            $"order:{placed.OrderId.Value}"))
            .Where(row => row.Type == "reservations.audit-recorded.v1")
            .Single(row => row.BodyJson.GetProperty("scopeKey").GetString() == "audit.orders.checkout-requested");
        Assert.Contains(record.BodyJson.GetProperty("changes").EnumerateArray(),
            change => change.GetProperty("field").GetString()!.Contains("buyer", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("ada@example.com", record.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("Lovelace", record.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_invalid_email_is_a_validation_problem_on_the_field()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S4");

        using var response = await customer.SendAsync(HttpMethod.Post, Route(placed.OrderId),
            new RequestCheckoutRequest { BuyerEmail = "not-an-email", BuyerName = "Ada" });

        await response.AssertValidationProblemAsync("BuyerEmail");
    }

    [Fact]
    public async Task A_lapsed_hold_and_a_cancelled_order_cannot_be_checked_out()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var lapsing = await customer.PlaceAsync(performanceId, "S5");
        var cancelling = await customer.PlaceAsync(performanceId, "S6");
        using var cancelled = await customer.SendAsync(
            HttpMethod.Post,
            $"/api/reservations/orders/{cancelling.OrderId}/cancel");
        api.Time.Advance(TimeSpan.FromMinutes(16));

        using var late = await customer.CheckoutAsync(lapsing.OrderId);
        using var ofCancelled = await customer.CheckoutAsync(cancelling.OrderId);

        await late.AssertProblemAsync(HttpStatusCode.Conflict, "orders.hold-expired");
        Assert.Equal(
            "cancelled",
            (await ofCancelled.AssertProblemAsync(HttpStatusCode.Conflict, "orders.not-pending")).GetParameter<string>(
                "state"));
    }

    [Fact]
    public async Task Another_customers_order_does_not_exist_and_readers_are_forbidden()
    {
        var performanceId = await api.OnSaleAsync();
        using var owner = api.Customer("owner");
        var placed = await owner.PlaceAsync(performanceId, "S7");
        using var other = api.Customer("intruder");
        using var reader = api.Reader();

        using var asOther = await other.CheckoutAsync(placed.OrderId);
        using var forbidden = await reader.CheckoutAsync(placed.OrderId);

        await asOther.AssertProblemAsync(HttpStatusCode.NotFound, "orders.not-found");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}
