using Moderato.Testing;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Domain.Tests.Orders;

public sealed class CancellingAnOrder
{
    [Theory]
    [InlineData(OrderState.Pending)]
    [InlineData(OrderState.AwaitingPayment)]
    public void An_unpaid_order_is_cancelled_and_raises_OrderCancelled_without_a_refund(OrderState state)
    {
        var order = Stored.InState(state);

        order.Cancel(CancellationReason.ByCustomer, Stored.Clock()).AssertSuccess();

        var cancelled = order.AssertRaised<OrderCancelled>();
        Assert.Equal((OrderState.Cancelled, CancellationReason.ByCustomer), (order.State, order.CancellationReason));
        Assert.Equal(
            (CancellationReason.ByCustomer, (Guid?)null, 0),
            (cancelled.Reason, cancelled.PaymentId, cancelled.RefundInCents));
    }

    [Fact]
    public void A_paid_order_is_cancelled_only_with_its_performance_and_then_its_payment_is_to_be_refunded()
    {
        var paymentId = Guid.NewGuid();
        var order = Stored.Paid(paymentId, seats: 2);

        Assert.Equal(
            OrderState.Paid,
            order.Cancel(
                CancellationReason.ByCustomer,
                Stored.Clock()).AssertFailure().Is<OrderErrors.NotCancellable>().State);
        order.Cancel(CancellationReason.PerformanceCancelled, Stored.Clock()).AssertSuccess();

        var cancelled = order.AssertRaised<OrderCancelled>();
        Assert.Equal((paymentId, 5000), (cancelled.PaymentId, cancelled.RefundInCents));
    }

    [Fact]
    public void Cancelling_a_cancelled_order_again_changes_nothing()
    {
        var order = Stored.Pending();
        order.Cancel(CancellationReason.ByCustomer, Stored.Clock()).AssertSuccess();
        order.DequeueEvents();

        order.Cancel(CancellationReason.PerformanceCancelled, Stored.Clock()).AssertSuccess();

        order.AssertNoEventsRaised();
        Assert.Equal(CancellationReason.ByCustomer, order.CancellationReason);
    }

    [Theory]
    [InlineData(OrderState.Expired)]
    [InlineData(OrderState.Refunded)]
    public void An_expired_or_refunded_order_cannot_be_cancelled(OrderState state) =>
        Assert.Equal(
            state,
            Stored.InState(state).Cancel(
                CancellationReason.PerformanceCancelled,
                Stored.Clock()).AssertFailure().Is<OrderErrors.NotCancellable>().State);
}
