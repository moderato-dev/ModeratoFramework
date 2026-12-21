using Moderato.Testing;
using Payments.Domain.Payments.Events;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Tests.Payments;

public sealed class CompletingAPayment
{
    [Fact]
    public void A_success_from_the_PSP_succeeds_the_payment_and_raises_PaymentSucceeded_with_the_amount()
    {
        var payment = StoredPayments.Pending();

        Assert.True(payment.Succeed("evt_1", StoredPayments.Clock()));

        Assert.Equal((PaymentState.Succeeded, StoredPayments.Now), (payment.State, payment.CompletedAt));
        Assert.Equal(
            new PaymentSucceeded(StoredPayments.Id, StoredPayments.OrderId, 5000, "EUR", StoredPayments.Now),
            payment.AssertRaised<PaymentSucceeded>());
    }

    [Fact]
    public void Succeeding_twice_is_no_error_and_raises_no_second_event()
    {
        var payment = StoredPayments.Pending();
        payment.Succeed("evt_1", StoredPayments.Clock());
        payment.DequeueEvents();

        Assert.False(payment.Succeed("evt_1", StoredPayments.Clock()));
        Assert.False(payment.Succeed("evt_2", StoredPayments.Clock()));

        payment.AssertNoEventsRaised();
        Assert.Equal(PaymentState.Succeeded, payment.State);
    }

    [Fact]
    public void A_success_after_the_cancellation_still_succeeds_because_the_PSP_has_the_money()
    {
        var payment = StoredPayments.Cancelled();

        Assert.True(payment.Succeed("evt_late", StoredPayments.Clock()));

        Assert.Equal(PaymentState.Succeeded, payment.State);
        payment.AssertRaised<PaymentSucceeded>();
    }

    [Fact]
    public void A_failure_from_the_PSP_fails_a_pending_payment_with_its_reason_and_raises_PaymentFailed()
    {
        var payment = StoredPayments.Pending();

        Assert.True(payment.Fail("evt_1", "card-declined", StoredPayments.Clock()));

        Assert.Equal((PaymentState.Failed, "card-declined"), (payment.State, payment.FailureReason));
        Assert.Equal(
            new PaymentFailed(StoredPayments.Id, StoredPayments.OrderId, "card-declined", StoredPayments.Now),
            payment.AssertRaised<PaymentFailed>());
    }

    [Fact]
    public void A_failure_after_a_success_or_repeated_changes_nothing()
    {
        var succeeded = StoredPayments.Succeeded();
        var failed = StoredPayments.Failed();

        Assert.False(succeeded.Fail("evt_2", "card-declined", StoredPayments.Clock()));
        Assert.False(failed.Fail("evt_failed", "card-declined", StoredPayments.Clock()));

        Assert.Equal((PaymentState.Succeeded, PaymentState.Failed), (succeeded.State, failed.State));
        succeeded.AssertNoEventsRaised();
        failed.AssertNoEventsRaised();
    }

    [Fact]
    public void A_notification_already_applied_is_ignored_even_when_it_reports_something_else()
    {
        var payment = StoredPayments.Pending();
        payment.Fail("evt_1", "card-declined", StoredPayments.Clock());

        Assert.False(payment.Succeed("evt_1", StoredPayments.Clock()));

        Assert.Equal(PaymentState.Failed, payment.State);
        Assert.Equal(["evt_1"], payment.ProviderEvents);
    }

    [Fact]
    public void Only_a_pending_payment_is_cancelled_and_cancelling_again_changes_nothing()
    {
        var pending = StoredPayments.Pending();
        var succeeded = StoredPayments.Succeeded();

        Assert.True(pending.Cancel(StoredPayments.Clock()));
        Assert.False(pending.Cancel(StoredPayments.Clock()));
        Assert.False(succeeded.Cancel(StoredPayments.Clock()));

        Assert.Equal(
            (PaymentState.Cancelled, StoredPayments.Now, PaymentState.Succeeded),
            (pending.State, pending.CompletedAt, succeeded.State));
    }
}
