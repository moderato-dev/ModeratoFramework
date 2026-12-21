using Moderato.Messaging;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Shared.Payments;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Ticketing.FlowTests.Fixtures;

namespace Ticketing.FlowTests.Flows;

/// <summary>
/// From the seat to the money: put on sale → hold → checkout → payment at the PSP → webhook → order paid or cancelled;
/// a hold that lapses while paying; a late success; repeated webhooks and messages. Run per transport by the derived
/// classes.
/// </summary>
public abstract class PayingForOrders<TApi>(
    TApi api
) where TApi : TicketingApi
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_paid_order_has_its_seats_sold_and_its_discount_code_redeemed()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.DiscountCodeAsync(performanceId, percentage: 20);
        using var buyer = api.Customer("flow-buyer-1");
        var orderId = await buyer.HoldAsync(performanceId, "S1", "S2");
        await buyer.ApplyCodeAsync(orderId, code);

        var payment = await api.CheckOutAsync(buyer, orderId);
        Assert.Equal((PaymentState.Pending, 4000), (payment.State, payment.AmountInCents));
        Assert.NotNull(payment.RedirectUrl);
        using var paid = await api.PspNotifiesAsync(payment);
        await api.SettleAsync(
            async () => (await buyer.OrderAsync(
                orderId)).State == OrderState.Paid && await api.RedemptionsAsync(code) == 1,
            Cancellation);

        Assert.Equal(
            (SeatState.Sold, SeatState.Sold),
            (await buyer.SeatAsync(performanceId, "S1"), await buyer.SeatAsync(performanceId, "S2")));
        Assert.Equal(PaymentState.Succeeded, (await buyer.FindPaymentAsync(orderId))!.State);
    }

    [Fact]
    public async Task A_declined_payment_cancels_the_order_and_frees_its_seats()
    {
        var performanceId = await api.OnSaleAsync();
        using var buyer = api.Customer("flow-buyer-2");
        var orderId = await buyer.HoldAsync(performanceId, "S3");
        var payment = await api.CheckOutAsync(buyer, orderId);

        using var declined = await api.PspNotifiesAsync(payment, "session.declined");
        await api.SettleAsync(async () => await buyer.SeatAsync(performanceId, "S3") == SeatState.Free, Cancellation);

        var order = await buyer.OrderAsync(orderId);
        Assert.Equal((OrderState.Cancelled, CancellationReason.PaymentFailed), (order.State, order.CancellationReason));
        Assert.Equal(
            (PaymentState.Failed, "card-declined"),
            ((await buyer.FindPaymentAsync(orderId))!.State, (await buyer.FindPaymentAsync(orderId))!.FailureReason));
    }

    [Fact]
    public async Task A_hold_lapsing_while_the_payment_is_pending_expires_the_order_and_cancels_the_PSP_payment()
    {
        var performanceId = await api.OnSaleAsync();
        using var buyer = api.Customer("flow-buyer-3");
        var orderId = await buyer.HoldAsync(performanceId, "S4");
        var payment = await api.CheckOutAsync(buyer, orderId);

        await api.PassAsync(TimeSpan.FromMinutes(16), Cancellation);
        await api.SettleAsync(
            async () => (await buyer.FindPaymentAsync(orderId))!.State == PaymentState.Cancelled,
            Cancellation);

        Assert.Equal(OrderState.Expired, (await buyer.OrderAsync(orderId)).State);
        Assert.Equal(SeatState.Free, await buyer.SeatAsync(performanceId, "S4"));
        Assert.Equal("cancelled", api.Psp.SessionOf(payment.PaymentId.Value).Status);
    }

    [Fact]
    public async Task A_success_that_arrives_after_the_order_expired_is_refunded()
    {
        var performanceId = await api.OnSaleAsync();
        using var buyer = api.Customer("flow-buyer-4");
        var orderId = await buyer.HoldAsync(performanceId, "S5");
        var payment = await api.CheckOutAsync(buyer, orderId);
        await api.PassAsync(TimeSpan.FromMinutes(16), Cancellation);
        await api.SettleAsync(
            async () => (await buyer.FindPaymentAsync(orderId))!.State == PaymentState.Cancelled,
            Cancellation);

        using var late = await api.PspNotifiesAsync(payment);
        await api.SettleAsync(
            async () => (await buyer.FindPaymentAsync(orderId))!.State == PaymentState.Refunded,
            Cancellation);

        Assert.Equal(OrderState.Expired, (await buyer.OrderAsync(orderId)).State);
        Assert.Equal(SeatState.Free, await buyer.SeatAsync(performanceId, "S5"));
        Assert.Single(api.Psp.CallsTo("/refunds"), call => call.IdempotencyKey == $"refund-{payment.PaymentId}");
    }

    [Fact]
    public async Task A_repeated_webhook_and_a_redelivered_payment_message_pay_the_order_once()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.DiscountCodeAsync(performanceId);
        using var buyer = api.Customer("flow-buyer-6");
        var orderId = await buyer.HoldAsync(performanceId, "S6");
        await buyer.ApplyCodeAsync(orderId, code);
        var payment = await api.CheckOutAsync(buyer, orderId);
        var eventId = $"evt_{Guid.NewGuid():N}";

        using var first = await api.PspNotifiesAsync(payment, eventId: eventId);
        using var again = await api.PspNotifiesAsync(payment, eventId: eventId);
        var succeeded = Assert.Single(
            await OutboxTables.ReadAsync(api.Database.ConnectionString, "payments", orderId.ToString()),
            row => row.Type == PaymentSucceededIntegrationEvent.MessageType);
        var subscription = $"reservations.{PaymentSucceededIntegrationEvent.MessageType}";
        var delivered = await api.DeliverAsync(subscription, succeeded, 1);
        var redelivered = await api.DeliverAsync(subscription, succeeded, 2);
        await api.SettleAsync(async () => await api.RedemptionsAsync(code) == 1, Cancellation);

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Duplicate), (delivered.Status, redelivered.Status));
        Assert.Equal(OrderState.Paid, (await buyer.OrderAsync(orderId)).State);
        Assert.Equal(SeatState.Sold, await buyer.SeatAsync(performanceId, "S6"));
        Assert.DoesNotContain(
            api.Psp.CallsTo("/refunds"),
            call => call.IdempotencyKey == $"refund-{payment.PaymentId}");
    }
}

[Trait("Category", "slow")]
public sealed class PayingForOrdersInProcess(
    TicketingApi api
) : PayingForOrders<TicketingApi>(api),
    IClassFixture<TicketingApi>;

/// <summary>
/// The same flows on Azure Service Bus (emulator) and Hangfire: opt-in, see <see cref="ServiceBusTicketingApi"/>.
/// </summary>
[Trait("Category", "slow")]
[Trait("Category", "servicebus")]
[Collection(OneServiceBusNamespace.Name)]
public sealed class PayingForOrdersOnServiceBus(
    ServiceBusTicketingApi api
) : PayingForOrders<ServiceBusTicketingApi>(api),
    IClassFixture<ServiceBusTicketingApi>;
