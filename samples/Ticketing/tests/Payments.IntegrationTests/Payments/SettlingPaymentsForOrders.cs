using System.Net;
using Moderato.Messaging;
using Moderato.Testing.Integration;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Shared.Payments;
using Payments.IntegrationTests.Fixtures;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Shared.Orders;
using PerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;
using ReservationsOrderId = Reservations.Domain.Shared.Orders.OrderId;

namespace Payments.IntegrationTests.Payments;

/// <summary>
/// Reservations' expired, cancelled and payment-rejected orders → the pending payment is cancelled at the PSP, a paid
/// one refunded.
/// </summary>
[Trait("Category", "slow")]
public sealed class SettlingPaymentsForOrders(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static ReservationsOrderId OrderOf(global::Payments.Domain.Payments.Payment payment) =>
        new(payment.OrderId.Value);

    private Task<DeliveryResult> ExpiredAsync(
        global::Payments.Domain.Payments.Payment payment,
        Guid? messageId = null,
        int deliveryCount = 1) =>
        api.DeliverAsync(
            OrderExpiredIntegrationEvent.MessageType,
            new OrderExpiredIntegrationEvent(
                OrderOf(payment),
                new PerformanceId(Guid.CreateVersion7()),
                api.Time.GetUtcNow()),
            payment.OrderId.ToString(),
            messageId: messageId,
            deliveryCount: deliveryCount);

    private async Task<global::Payments.Domain.Payments.Payment> SucceededAsync()
    {
        var payment = await api.CheckedOutAsync();
        using var notified = await api.NotifyAsync(api.NotificationFor(payment));
        await notified.AssertStatusAsync(HttpStatusCode.OK);
        return payment;
    }

    [Fact]
    public async Task An_expired_order_cancels_its_pending_payment_at_the_PSP_once_even_when_delivered_twice()
    {
        var payment = await api.CheckedOutAsync();
        var messageId = Guid.CreateVersion7();

        var first = await ExpiredAsync(payment, messageId);
        var duplicate = await ExpiredAsync(payment, messageId, deliveryCount: 2);

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Duplicate), (first.Status, duplicate.Status));
        Assert.Equal(PaymentState.Cancelled, (await api.ReloadAsync(payment)).State);
        Assert.Single(api.Psp.CallsTo($"{payment.ProviderReference}/cancel"));
        Assert.Equal("cancelled", api.Psp.SessionOf(payment.Id.Value).Status);
    }

    [Fact]
    public async Task When_the_buyer_completed_the_session_meanwhile_the_payment_stays_pending_for_the_notification()
    {
        var payment = await api.CheckedOutAsync();
        api.Psp.Complete(payment.Id.Value);

        var delivered = await ExpiredAsync(payment);

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.Equal(PaymentState.Pending, (await api.ReloadAsync(payment)).State);
    }

    [Fact]
    public async Task An_order_cancelled_before_payment_cancels_its_pending_payment()
    {
        var payment = await api.CheckedOutAsync();

        var delivered = await api.DeliverAsync(
            OrderCancelledIntegrationEvent.MessageType,
            new OrderCancelledIntegrationEvent(
                OrderOf(payment),
                new PerformanceId(Guid.CreateVersion7()),
                CancellationReason.ByCustomer,
                null,
                0,
                "EUR",
                api.Time.GetUtcNow()),
            payment.OrderId.ToString());

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.Equal(PaymentState.Cancelled, (await api.ReloadAsync(payment)).State);
    }

    [Fact]
    public async Task A_paid_order_cancelled_with_its_performance_is_refunded_in_full()
    {
        var payment = await SucceededAsync();

        var delivered = await api.DeliverAsync(OrderCancelledIntegrationEvent.MessageType,
            new OrderCancelledIntegrationEvent(
                OrderOf(payment),
                new PerformanceId(Guid.CreateVersion7()),
                CancellationReason.PerformanceCancelled,
                payment.Id.Value,
                5000,
                "EUR",
                api.Time.GetUtcNow()),
            payment.OrderId.ToString());
        await api.RelayAsync(Cancellation);

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        var stored = await api.ReloadAsync(payment);
        Assert.Equal(
            (PaymentState.Refunded, "Order cancelled: PerformanceCancelled"),
            (stored.State, stored.RefundReason));
        Assert.Single(api.Psp.CallsTo("/refunds"), call => call.IdempotencyKey == $"refund-{payment.Id}");
    }

    [Fact]
    public async Task A_payment_the_order_rejected_is_refunded_once_even_when_rejection_and_refund_repeat()
    {
        var payment = await SucceededAsync();
        var rejected = new OrderPaymentRejectedIntegrationEvent(
            OrderOf(payment),
            payment.Id.Value,
            5000,
            "EUR",
            PaymentRejectionReason.OrderExpired,
            api.Time.GetUtcNow());

        var first = await api.DeliverAsync(
            OrderPaymentRejectedIntegrationEvent.MessageType,
            rejected,
            payment.OrderId.ToString());
        var again = await api.DeliverAsync(
            OrderPaymentRejectedIntegrationEvent.MessageType,
            rejected,
            payment.OrderId.ToString());
        var requests = (await PaymentsTables.ReadOutboxAsync(api.Database.ConnectionString, payment.OrderId.ToString()))
            .Count(row => row.Type == RefundRequestedIntegrationEvent.MessageType);
        await api.RelayAsync(Cancellation);

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Handled, 1), (first.Status, again.Status, requests));
        Assert.Equal(PaymentState.Refunded, (await api.ReloadAsync(payment)).State);
        Assert.Single(api.Psp.CallsTo("/refunds"), call => call.IdempotencyKey == $"refund-{payment.Id}");
    }
}
