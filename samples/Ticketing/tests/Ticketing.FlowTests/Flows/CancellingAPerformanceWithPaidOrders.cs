using Payments.Domain.Shared.Payments;
using Reservations.Domain.Shared.Orders;
using Ticketing.FlowTests.Fixtures;
using OrderId = Reservations.Domain.Shared.Orders.OrderId;

namespace Ticketing.FlowTests.Flows;

/// <summary>
/// Catalog cancels a performance with paid orders → Reservations cancels each order → Payments refunds each payment in
/// full.
/// </summary>
public abstract class CancellingAPerformanceWithPaidOrders<TApi>(
    TApi api
) where TApi : TicketingApi
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<(OrderId OrderId, PaymentId PaymentId)> PaidAsync(
        HttpClient buyer,
        Reservations.Domain.Shared.Seatings.PerformanceId performanceId,
        string seat)
    {
        var orderId = await buyer.HoldAsync(performanceId, seat);
        var payment = await api.CheckOutAsync(buyer, orderId);
        using var paid = await api.PspNotifiesAsync(payment);
        await api.SettleAsync(async () => (await buyer.OrderAsync(orderId)).State == OrderState.Paid, Cancellation);
        return (orderId, payment.PaymentId);
    }

    [Fact]
    public async Task Every_paid_order_is_cancelled_and_its_payment_refunded_in_full()
    {
        var performanceId = await api.OnSaleAsync();
        using var ada = api.Customer("flow-buyer-5a");
        using var grace = api.Customer("flow-buyer-5b");
        var first = await PaidAsync(ada, performanceId, "S7");
        var second = await PaidAsync(grace, performanceId, "S8");

        await api.CancelPerformanceAsync(performanceId);
        await api.SettleAsync(async () =>
            (await ada.FindPaymentAsync(first.OrderId))!.State == PaymentState.Refunded
            && (await grace.FindPaymentAsync(second.OrderId))!.State == PaymentState.Refunded, Cancellation);

        var orders = new[] { await ada.OrderAsync(first.OrderId), await grace.OrderAsync(second.OrderId) };
        Assert.All(
            orders,
            order => Assert.Equal(
                (OrderState.Cancelled, CancellationReason.PerformanceCancelled),
                (order.State, order.CancellationReason)));
        Assert.Single(api.Psp.CallsTo("/refunds"), call => call.IdempotencyKey == $"refund-{first.PaymentId}");
        Assert.Single(api.Psp.CallsTo("/refunds"), call => call.IdempotencyKey == $"refund-{second.PaymentId}");
    }
}

[Trait("Category", "slow")]
public sealed class CancellingAPerformanceWithPaidOrdersInProcess(
    TicketingApi api
) : CancellingAPerformanceWithPaidOrders<TicketingApi>(api),
    IClassFixture<TicketingApi>;

/// <summary>
/// The same flow on Azure Service Bus (emulator) and Hangfire: opt-in, see <see cref="ServiceBusTicketingApi"/>.
/// </summary>
[Trait("Category", "slow")]
[Trait("Category", "servicebus")]
[Collection(OneServiceBusNamespace.Name)]
public sealed class CancellingAPerformanceWithPaidOrdersOnServiceBus(
    ServiceBusTicketingApi api
) : CancellingAPerformanceWithPaidOrders<ServiceBusTicketingApi>(api),
    IClassFixture<ServiceBusTicketingApi>;
