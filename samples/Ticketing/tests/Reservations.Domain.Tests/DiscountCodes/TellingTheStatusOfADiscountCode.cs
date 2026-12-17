using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Tests.DiscountCodes;

public sealed class TellingTheStatusOfADiscountCode
{
    [Fact]
    public void An_active_code_in_its_validity_with_redemptions_left_is_active() =>
        Assert.Equal(DiscountCodeStatus.Active, Stored.Code().StatusAt(Stored.Now));

    [Theory]
    [InlineData(-2, DiscountCodeStatus.Scheduled)]
    [InlineData(30, DiscountCodeStatus.Expired)]
    public void Outside_its_validity_a_code_is_scheduled_or_expired(int days, DiscountCodeStatus expected) =>
        Assert.Equal(expected, Stored.Code().StatusAt(Stored.Now.AddDays(days)));

    [Fact]
    public void A_code_redeemed_as_often_as_allowed_is_exhausted_with_no_uses_remaining()
    {
        var code = Stored.Code(maxRedemptions: 1, redemptions: [new OrderId(Guid.NewGuid())]);

        Assert.Equal((DiscountCodeStatus.Exhausted, 0), (code.StatusAt(Stored.Now), code.RemainingRedemptions));
    }

    [Fact]
    public void A_deactivated_code_is_deactivated_even_after_it_expired() =>
        Assert.Equal(DiscountCodeStatus.Deactivated, Stored.Code(isActive: false).StatusAt(Stored.Now.AddDays(30)));

    [Fact]
    public void The_remaining_uses_are_the_maximum_minus_the_redemptions() =>
        Assert.Equal(98, Stored.Code(maxRedemptions: 100, redemptions: [new OrderId(Guid.NewGuid()), new OrderId(Guid.NewGuid())]).RemainingRedemptions);
}
