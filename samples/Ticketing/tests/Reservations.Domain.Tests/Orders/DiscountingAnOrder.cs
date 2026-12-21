using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Tests.Orders;

/// <summary>
/// The group discount (≥ 4 tickets: 10 %) or the discount code, whichever is larger (a tie goes to the group discount);
/// never both. The amount is rounded to whole cents half away from zero; the total never drops below 50 % of the
/// subtotal.
/// </summary>
public sealed class DiscountingAnOrder
{
    [Fact]
    public void Fewer_than_4_tickets_and_no_code_get_no_discount() =>
        Assert.Null(Stored.Pending(seats: 3).Discount);

    [Fact]
    public void From_4_tickets_the_order_gets_the_group_discount_of_10_percent()
    {
        var order = Stored.Pending(seats: 4);

        Assert.Equal(new OrderDiscount(DiscountKind.Group, 10, 1000, null), order.Discount);
        Assert.Equal(9000, order.TotalInCents);
    }

    [Fact]
    public void A_larger_code_beats_the_group_discount_and_they_are_never_stacked()
    {
        var order = Stored.Pending(seats: 4, code: Stored.Applied(15));

        Assert.Equal(
            (DiscountKind.Code, 15, 1500),
            (order.Discount!.Kind, order.Discount.Percentage, order.Discount.AmountInCents));
        Assert.Equal(8500, order.TotalInCents);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    public void A_code_not_larger_than_the_group_discount_leaves_the_group_discount(int percentage) =>
        Assert.Equal(DiscountKind.Group, Stored.Pending(seats: 4, code: Stored.Applied(percentage)).Discount!.Kind);

    [Fact]
    public void The_total_never_drops_below_half_of_the_subtotal()
    {
        var order = Stored.Pending(seats: 1, code: Stored.Applied(80));

        Assert.Equal((1250, 1250), (order.Discount!.AmountInCents, order.TotalInCents));
    }

    [Theory]
    [InlineData(1999, 15, 300)]    // 299.85
    [InlineData(1010, 15, 152)]    // 151.5: half away from zero
    [InlineData(999, 100, 499)]    // the total stays 500 = 999 / 2 rounded up
    public void The_amount_is_rounded_to_whole_cents(int subtotal, int percentage, int expected) =>
        Assert.Equal(expected, DiscountPolicy.AmountOf(subtotal, percentage));
}
