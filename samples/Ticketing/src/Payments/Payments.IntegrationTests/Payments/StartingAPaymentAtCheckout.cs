using System.Text.Json;
using Moderato.Messaging;
using Payments.Domain.Shared.Payments;
using Payments.IntegrationTests.Fixtures;
using Reservations.Application.Contracts.Orders;
using PerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;
using ReservationsOrderId = Reservations.Domain.Shared.Orders.OrderId;
using ReservationsOrderState = Reservations.Domain.Shared.Orders.OrderState;

namespace Payments.IntegrationTests.Payments;

[Trait("Category", "slow")]
public sealed class StartingAPaymentAtCheckout(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private (ReservationsOrderId OrderId, OrderCheckoutRequestedIntegrationEvent Checkout) Order(
        int amountInCents = 5000,
        ReservationsOrderState state = ReservationsOrderState.AwaitingPayment,
        int? checkoutAmount = null)
    {
        var orderId = new ReservationsOrderId(Guid.CreateVersion7());
        var expiresAt = api.Time.GetUtcNow().AddMinutes(15);
        api.Orders.Add(new PayableOrder(orderId, amountInCents, "EUR", state, expiresAt, "customer-1"));
        return (orderId, new OrderCheckoutRequestedIntegrationEvent(
            orderId,
            new PerformanceId(Guid.CreateVersion7()),
            checkoutAmount ?? amountInCents,
            "EUR",
            "ada@example.com",
            "Ada Lovelace",
            expiresAt));
    }

    [Fact]
    public async Task A_checkout_starts_a_pending_payment_and_a_session_keyed_by_the_payment_in_the_tenants_account()
    {
        var (orderId, checkout) = Order(amountInCents: 4200);

        var delivered = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            checkout,
            orderId.ToString());
        await api.RelayAsync(Cancellation);

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        var payment = await api.PaymentForOrderAsync(new OrderId(orderId.Value));
        Assert.NotNull(payment);
        Assert.Equal(
            (PaymentState.Pending, 4200, "EUR", "customer-1"),
            (payment.State, payment.AmountInCents, payment.Currency, payment.CustomerId));
        var opened = Assert.Single(
            api.Psp.CallsTo("sessions"),
            call => call.Body!.Contains(payment.Id.ToString(), StringComparison.Ordinal));
        Assert.Equal(payment.Id.ToString(), opened.IdempotencyKey);
        Assert.Equal(PaymentsApi.Acme, JsonElement.Parse(opened.Body!).GetProperty("merchantAccount").GetString());
        Assert.Equal(
            $"https://ticketing.test/booking/orders/{orderId}",
            JsonElement.Parse(opened.Body!).GetProperty("returnUrl").GetString());
        Assert.Equal(api.Psp.SessionOf(payment.Id.Value).Id, payment.ProviderReference);
        Assert.Equal(new Uri($"https://psp.test/sessions/{payment.ProviderReference}"), payment.RedirectUrl);
    }

    [Fact]
    public async Task A_checkout_delivered_twice_or_sent_again_starts_one_payment()
    {
        var (orderId, checkout) = Order();
        var messageId = Guid.CreateVersion7();

        var first = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            checkout,
            orderId.ToString(),
            messageId: messageId);
        var duplicate = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            checkout,
            orderId.ToString(),
            messageId: messageId,
            deliveryCount: 2);
        var again = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            checkout,
            orderId.ToString());
        await api.RelayAsync(Cancellation);

        Assert.Equal(
            (DeliveryStatus.Handled, DeliveryStatus.Duplicate, DeliveryStatus.Handled),
            (first.Status, duplicate.Status, again.Status));
        var payment = await api.PaymentForOrderAsync(new OrderId(orderId.Value));
        Assert.Single(api.Psp.CallsTo("sessions"), call => call.IdempotencyKey == payment!.Id.ToString());
    }

    [Fact]
    public async Task A_checkout_whose_amount_differs_from_the_order_is_rejected_and_starts_nothing()
    {
        var (orderId, checkout) = Order(amountInCents: 5000, checkoutAmount: 4000);

        var delivered = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            checkout,
            orderId.ToString());

        Assert.Equal(DeliveryStatus.Rejected, delivered.Status);
        Assert.Contains("payments.order-not-payable", delivered.Reason, StringComparison.Ordinal);
        Assert.Null(await api.PaymentForOrderAsync(new OrderId(orderId.Value)));
    }

    [Fact]
    public async Task A_checkout_for_an_order_that_no_longer_awaits_payment_or_does_not_exist_is_rejected()
    {
        var (expiredId, expired) = Order(state: ReservationsOrderState.Expired);
        var unknownId = new ReservationsOrderId(Guid.CreateVersion7());
        var unknown = expired with { OrderId = unknownId };

        var first = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            expired,
            expiredId.ToString());
        var second = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            unknown,
            unknownId.ToString());

        Assert.Equal((DeliveryStatus.Rejected, DeliveryStatus.Rejected), (first.Status, second.Status));
    }

    [Fact]
    public async Task The_payment_is_the_checkouts_tenants_and_does_not_exist_in_another_tenant()
    {
        var (orderId, checkout) = Order();

        var delivered = await api.DeliverAsync(
            OrderCheckoutRequestedIntegrationEvent.MessageType,
            checkout,
            orderId.ToString(),
            tenant: PaymentsApi.Globex);

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.NotNull(await api.PaymentForOrderAsync(new OrderId(orderId.Value), PaymentsApi.Globex));
        Assert.Null(await api.PaymentForOrderAsync(new OrderId(orderId.Value), PaymentsApi.Acme));
    }
}
