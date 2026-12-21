using Moderato.Testing;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Tests.DiscountCodes;

public sealed class ApplyingTheRulesOfADiscountCode
{
    [Fact]
    public void An_active_code_in_its_validity_with_redemptions_left_applies_to_any_performance() =>
        Stored.Code().CheckApplicableTo(Stored.OtherPerformanceId, Stored.Now).AssertSuccess();

    [Fact]
    public void A_deactivated_code_does_not_apply()
    {
        var code = Stored.Code();
        code.Deactivate();
        code.Deactivate();   // idempotent

        Assert.Equal(
            DiscountCodeProblem.Inactive,
            code.CheckApplicableTo(
                Stored.PerformanceId,
                Stored.Now).AssertFailure().Is<DiscountCodeErrors.NotApplicable>().Reason);
    }

    [Theory]
    [InlineData(-2, DiscountCodeProblem.NotYetValid)]
    [InlineData(30, DiscountCodeProblem.Expired)]
    public void A_code_applies_only_in_its_validity(int days, DiscountCodeProblem expected) =>
        Assert.Equal(
            expected,
            Stored.Code().CheckApplicableTo(
                Stored.PerformanceId,
                Stored.Now.AddDays(days)).AssertFailure().Is<DiscountCodeErrors.NotApplicable>().Reason);

    [Fact]
    public void A_code_redeemed_as_often_as_allowed_is_exhausted() =>
        Assert.Equal(DiscountCodeProblem.Exhausted, Stored.Code(
            maxRedemptions: 2,
            redemptions: [new OrderId(Guid.NewGuid()), new OrderId(Guid.NewGuid())])
            .CheckApplicableTo(
                Stored.PerformanceId,
                Stored.Now).AssertFailure().Is<DiscountCodeErrors.NotApplicable>().Reason);

    [Fact]
    public void A_code_for_one_performance_does_not_apply_to_another() =>
        Assert.Equal(
            DiscountCodeProblem.OtherPerformance,
            Stored.Code(performanceId: Stored.PerformanceId).CheckApplicableTo(
                Stored.OtherPerformanceId,
                Stored.Now).AssertFailure().Is<DiscountCodeErrors.NotApplicable>().Reason);

    [Fact]
    public void A_paid_order_redeems_the_code_once_however_often_it_is_told()
    {
        var code = Stored.Code();

        Assert.True(code.Redeem(Stored.OrderId));
        Assert.False(code.Redeem(Stored.OrderId));

        Assert.Equal(1, code.RedemptionCount);
    }
}
