using Moderato.Testing;
using Reservations.Domain.Orders;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Domain.Tests.Orders;

public sealed class RequestingCheckout
{
    [Fact]
    public void Checkout_fixes_the_amount_and_raises_OrderCheckoutRequested_for_the_buyer()
    {
        var order = Stored.Pending(seats: 4);

        order.RequestCheckout(Stored.Buyer(), Stored.Clock()).AssertSuccess();

        Assert.Equal(OrderState.AwaitingPayment, order.State);
        var requested = order.AssertRaised<OrderCheckoutRequested>();
        Assert.Equal(
            (9000, "EUR", "ada@example.com", Stored.Now.AddMinutes(15)),
            (requested.AmountInCents, requested.Currency, requested.Buyer.Email, requested.ExpiresAt));
    }

    [Fact]
    public void The_same_checkout_again_is_accepted_without_a_second_event()
    {
        var order = Stored.Pending();
        order.RequestCheckout(Stored.Buyer(), Stored.Clock()).AssertSuccess();
        order.DequeueEvents();

        order.RequestCheckout(Stored.Buyer(), Stored.Clock()).AssertSuccess();

        order.AssertNoEventsRaised();
    }

    [Fact]
    public void A_free_order_is_paid_at_once_without_a_payment()
    {
        var order = Stored.Free();

        order.RequestCheckout(Stored.Buyer(), Stored.Clock()).AssertSuccess();

        Assert.Equal((OrderState.Paid, null, Stored.Now), (order.State, order.PaymentId, order.PaidAt));
        var paid = Assert.IsType<OrderPaid>(Assert.Single(order.DequeueEvents()));
        Assert.Equal((null, 0), (paid.PaymentId, paid.AmountInCents));

        order.RequestCheckout(Stored.Buyer(), Stored.Clock()).AssertSuccess();
        order.AssertNoEventsRaised();
    }

    [Fact]
    public void Another_buyer_cannot_check_out_an_order_awaiting_payment()
    {
        var other = Buyer.Create("grace@example.com", "Grace Hopper").AssertSuccess();

        Assert.Equal(
            OrderState.AwaitingPayment,
            Stored.AwaitingPayment().RequestCheckout(
                other,
                Stored.Clock()).AssertFailure().Is<OrderErrors.NotPending>().State);
    }

    [Fact]
    public void A_lapsed_hold_cannot_check_out()
    {
        var clock = Stored.Clock();
        clock.Advance(TimeSpan.FromMinutes(15));

        Stored.Pending().RequestCheckout(Stored.Buyer(), clock).AssertFailure().Is<OrderErrors.HoldExpired>();
    }

    [Theory]
    [InlineData("not-an-email", "Ada", BuyerProblem.EmailInvalid)]
    [InlineData("a@b@c", "Ada", BuyerProblem.EmailInvalid)]
    [InlineData("ada@example.com", "  ", BuyerProblem.NameEmpty)]
    public void The_buyer_needs_an_email_address_and_a_name(string email, string name, BuyerProblem expected) =>
        Assert.Equal(expected, Buyer.Create(email, name).AssertFailure().Is<OrderErrors.InvalidBuyer>().Reason);
}
