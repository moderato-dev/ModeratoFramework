using Moderato.Testing;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Domain.Tests.Orders;

public sealed class ApplyingADiscountCode
{
    [Fact]
    public void A_valid_code_becomes_the_orders_discount()
    {
        var order = Stored.Pending(seats: 2);

        order.ApplyDiscountCode(Stored.Code(percentage: 20), Stored.Clock()).AssertSuccess();

        Assert.Equal(
            ("SPRING20", DiscountKind.Code, 4000),
            (order.DiscountCode!.Code, order.Discount!.Kind, order.TotalInCents));
    }

    [Fact]
    public void A_code_that_does_not_apply_says_why()
    {
        var error = Stored.Pending().ApplyDiscountCode(
            Stored.Code(isActive: false),
            Stored.Clock()).AssertFailure().Is<DiscountCodeErrors.NotApplicable>();

        Assert.Equal(DiscountCodeProblem.Inactive, error.Reason);
    }

    [Fact]
    public void Only_a_pending_order_changes_its_discount()
    {
        var order = Stored.AwaitingPayment();

        Assert.Equal(
            OrderState.AwaitingPayment,
            order.ApplyDiscountCode(Stored.Code(), Stored.Clock()).AssertFailure().Is<OrderErrors.NotPending>().State);
        Assert.Equal(
            OrderState.AwaitingPayment,
            order.RemoveDiscountCode().AssertFailure().Is<OrderErrors.NotPending>().State);
    }

    [Fact]
    public void A_lapsed_hold_takes_no_code()
    {
        var clock = Stored.Clock();
        clock.Advance(TimeSpan.FromMinutes(15));

        var error = Stored.Pending().ApplyDiscountCode(
            Stored.Code(),
            clock).AssertFailure().Is<OrderErrors.HoldExpired>();

        Assert.Equal(Stored.Now.AddMinutes(15), error.ExpiredAt);
    }

    [Fact]
    public void Removing_the_code_leaves_the_group_discount()
    {
        var order = Stored.Pending(seats: 4, code: Stored.Applied(25));

        order.RemoveDiscountCode().AssertSuccess();
        order.RemoveDiscountCode().AssertSuccess();   // idempotent

        Assert.Null(order.DiscountCode);
        Assert.Equal(DiscountKind.Group, order.Discount!.Kind);
    }
}
