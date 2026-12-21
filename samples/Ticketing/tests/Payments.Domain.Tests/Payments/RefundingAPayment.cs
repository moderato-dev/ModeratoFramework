using Moderato.Testing;
using Payments.Domain.Payments.Events;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Domain.Tests.Payments;

public sealed class RefundingAPayment
{
    [Fact]
    public void A_refund_of_a_succeeded_payment_is_requested_once_with_its_reason()
    {
        var payment = StoredPayments.Succeeded();

        payment.RequestRefund("Performance cancelled").AssertSuccess();
        payment.RequestRefund("Asked again").AssertSuccess();

        Assert.Equal(
            (true, "Performance cancelled", PaymentState.Succeeded),
            (payment.IsRefundRequested, payment.RefundReason, payment.State));
        Assert.Equal(
            new RefundRequested(StoredPayments.Id, StoredPayments.OrderId, "Performance cancelled"),
            Assert.Single(payment.DequeueEvents()));
    }

    [Theory]
    [InlineData(PaymentState.Pending)]
    [InlineData(PaymentState.Failed)]
    [InlineData(PaymentState.Cancelled)]
    public void A_payment_that_never_succeeded_cannot_be_refunded(PaymentState state)
    {
        var payment = state switch
        {
            PaymentState.Pending => StoredPayments.Pending(),
            PaymentState.Failed => StoredPayments.Failed(),
            _ => StoredPayments.Cancelled(),
        };

        var error = payment.RequestRefund("Because").AssertFailure().Is<PaymentErrors.NotRefundable>();

        Assert.Equal(state, error.State);
        payment.AssertNoEventsRaised();
    }

    [Fact]
    public void Asking_to_refund_a_refunded_payment_is_accepted_without_an_event()
    {
        var payment = StoredPayments.Refunded();

        payment.RequestRefund("Again").AssertSuccess();

        payment.AssertNoEventsRaised();
    }

    [Fact]
    public void The_PSP_paying_the_refund_refunds_the_payment_once_and_raises_PaymentRefunded()
    {
        var payment = StoredPayments.RefundRequested();

        Assert.True(payment.CompleteRefund("re_9", StoredPayments.Clock()));
        Assert.False(payment.CompleteRefund("re_9", StoredPayments.Clock()));

        Assert.Equal(
            (PaymentState.Refunded, "re_9", StoredPayments.Now),
            (payment.State, payment.RefundReference, payment.RefundedAt));
        Assert.Equal(
            new PaymentRefunded(StoredPayments.Id, StoredPayments.OrderId, 5000, "EUR", StoredPayments.Now),
            Assert.Single(payment.DequeueEvents()));
    }

    [Fact]
    public void A_refund_that_was_not_requested_is_not_completed()
    {
        var payment = StoredPayments.Succeeded();

        Assert.False(payment.CompleteRefund("re_9", StoredPayments.Clock()));

        Assert.Equal(PaymentState.Succeeded, payment.State);
    }
}
