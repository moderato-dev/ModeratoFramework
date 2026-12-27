using Moderato.Testing;
using Payments.Domain.Payments;
using Payments.Domain.Payments.Events;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Domain.Tests.Payments;

public sealed class StartingAPayment
{
    [Fact]
    public void A_payment_starts_pending_for_the_order_amount_and_raises_PaymentStarted_to_open_the_session()
    {
        var amount = Money.Create(5000, "EUR").AssertSuccess();

        var payment = Payment.Start(StoredPayments.OrderId, "customer-1", amount, StoredPayments.Clock());

        Assert.Equal(
            (PaymentState.Pending, 5000, "EUR", StoredPayments.Now),
            (payment.State, payment.AmountInCents, payment.Currency, payment.StartedAt));
        Assert.Null(payment.ProviderReference);
        Assert.Equal(new PaymentStarted(payment.Id, StoredPayments.OrderId), payment.AssertRaised<PaymentStarted>());
    }

    [Theory]
    [InlineData(0, "EUR", MoneyProblem.NotPositive)]
    [InlineData(-1, "EUR", MoneyProblem.NotPositive)]
    [InlineData(5000, "", MoneyProblem.UnknownCurrency)]
    [InlineData(5000, "eur", MoneyProblem.UnknownCurrency)]
    [InlineData(5000, "EURO", MoneyProblem.UnknownCurrency)]
    public void Money_is_more_than_zero_in_a_three_letter_currency(int cents, string currency, MoneyProblem expected) =>
        Assert.Equal(
            expected,
            Money.Create(cents, currency).AssertFailure().Is<PaymentErrors.InvalidMoney>().Reason);

    [Fact]
    public void The_session_is_recorded_once_and_only_while_pending()
    {
        var payment = StoredPayments.Pending(providerReference: null);
        var cancelled = StoredPayments.Cancelled();
        var session = new PaymentSession("sess_9", new Uri("https://psp.test/sessions/sess_9"));

        Assert.True(payment.AttachSession(session));
        Assert.False(
            payment.AttachSession(new PaymentSession("sess_other", new Uri("https://psp.test/sessions/sess_other"))));
        Assert.False(cancelled.AttachSession(session));

        Assert.Equal(("sess_9", session.RedirectUrl), (payment.ProviderReference, payment.RedirectUrl));
    }
}
