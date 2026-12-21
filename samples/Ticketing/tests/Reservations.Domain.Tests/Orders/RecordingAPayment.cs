using Moderato.Testing;
using Reservations.Domain.Orders;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Tests.Orders;

public sealed class RecordingAPayment
{
    private static readonly Guid PaymentId = Guid.Parse("0193a6f2-7c41-7d2e-9b10-0000000000ba");

    [Fact]
    public void A_payment_of_the_total_in_time_pays_the_order_and_raises_OrderPaid_with_its_seats()
    {
        var order = Stored.AwaitingPayment(seats: 2);

        Assert.Equal(PaymentOutcome.Paid, order.RecordPayment(PaymentId, 5000, Stored.Clock()));

        Assert.Equal((OrderState.Paid, PaymentId, Stored.Now), (order.State, order.PaymentId, order.PaidAt));
        var paid = order.AssertRaised<OrderPaid>();
        Assert.Equal(5000, paid.AmountInCents);
        Assert.Equal(["S1", "S2"], paid.Seats);
    }

    [Fact]
    public void Paying_with_a_discount_code_as_the_discount_redeems_it_once()
    {
        var order = Stored.AwaitingPayment(seats: 2, code: Stored.Applied(20));

        order.RecordPayment(PaymentId, 4000, Stored.Clock());

        Assert.Equal(Stored.OrderId, order.AssertRaised<DiscountCodeUsed>().OrderId);
    }

    [Fact]
    public void The_same_payment_delivered_twice_is_a_duplicate_with_no_second_event()
    {
        var order = Stored.AwaitingPayment();
        order.RecordPayment(PaymentId, 5000, Stored.Clock());
        order.DequeueEvents();

        Assert.Equal(PaymentOutcome.Duplicate, order.RecordPayment(PaymentId, 5000, Stored.Clock()));
        order.AssertNoEventsRaised();
    }

    [Fact]
    public void A_payment_after_the_hold_lapsed_expires_the_order_and_is_rejected_for_a_refund()
    {
        var clock = Stored.Clock();
        clock.Advance(TimeSpan.FromMinutes(15));
        var order = Stored.AwaitingPayment();

        Assert.Equal(PaymentOutcome.Rejected, order.RecordPayment(PaymentId, 5000, clock));

        Assert.Equal(OrderState.Expired, order.State);
        var events = order.DequeueEvents();
        Assert.Contains(events, e => e is OrderExpired);
        Assert.Contains(
            events,
            e => e is OrderPaymentRejected { Reason: PaymentRejectionReason.OrderExpired, AmountInCents: 5000 });
    }

    [Theory]
    [InlineData(OrderState.Cancelled, PaymentRejectionReason.OrderCancelled)]
    [InlineData(OrderState.Expired, PaymentRejectionReason.OrderExpired)]
    [InlineData(OrderState.Refunded, PaymentRejectionReason.OrderRefunded)]
    [InlineData(OrderState.Pending, PaymentRejectionReason.NotCheckedOut)]
    [InlineData(OrderState.Paid, PaymentRejectionReason.AlreadyPaid)]
    public void A_payment_the_order_cannot_take_is_rejected_and_the_order_is_unchanged(
        OrderState state,
        PaymentRejectionReason expected)
    {
        var order = Stored.InState(state);

        Assert.Equal(PaymentOutcome.Rejected, order.RecordPayment(PaymentId, 5000, Stored.Clock()));

        Assert.Equal((state, expected), (order.State, order.AssertRaised<OrderPaymentRejected>().Reason));
    }

    [Fact]
    public void A_payment_of_another_amount_is_rejected_and_the_order_keeps_waiting()
    {
        var order = Stored.AwaitingPayment(seats: 2);

        Assert.Equal(PaymentOutcome.Rejected, order.RecordPayment(PaymentId, 4999, Stored.Clock()));
        Assert.Equal(PaymentOutcome.Duplicate, order.RecordPayment(PaymentId, 4999, Stored.Clock()));

        Assert.Equal(OrderState.AwaitingPayment, order.State);
        Assert.Equal(PaymentRejectionReason.AmountMismatch, order.AssertRaised<OrderPaymentRejected>().Reason);
    }

    [Fact]
    public void A_failed_payment_cancels_the_order_awaiting_it()
    {
        var order = Stored.AwaitingPayment();

        Assert.True(order.RecordPaymentFailure(Stored.Clock()));
        Assert.False(order.RecordPaymentFailure(Stored.Clock()));   // idempotent

        Assert.Equal((OrderState.Cancelled, CancellationReason.PaymentFailed), (order.State, order.CancellationReason));
        Assert.Equal(0, order.AssertRaised<OrderCancelled>().RefundInCents);
    }

    [Theory]
    [InlineData(OrderState.Paid)]
    [InlineData(OrderState.Expired)]
    [InlineData(OrderState.Pending)]
    public void A_failed_payment_leaves_any_other_order_alone(OrderState state)
    {
        var order = Stored.InState(state);

        Assert.False(order.RecordPaymentFailure(Stored.Clock()));
        Assert.Equal(state, order.State);
    }
}
