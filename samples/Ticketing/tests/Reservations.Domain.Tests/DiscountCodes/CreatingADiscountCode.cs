using Moderato.Testing;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Domain.Tests.DiscountCodes;

public sealed class CreatingADiscountCode
{
    private static readonly DateTimeOffset From = Stored.Now;
    private static readonly DateTimeOffset Until = Stored.Now.AddDays(30);

    [Fact]
    public void A_new_code_is_active_upper_cased_and_unredeemed()
    {
        var code = DiscountCode.Create(
            " spring-20 ",
            20,
            From,
            Until,
            100,
            Stored.PerformanceId,
            Stored.Clock()).AssertSuccess();

        Assert.Equal(
            ("SPRING-20", 20, true, 0, (Reservations.Domain.Shared.Seatings.PerformanceId?)Stored.PerformanceId),
            (code.Code, code.Percentage, code.IsActive, code.RedemptionCount, code.PerformanceId));
    }

    [Theory]
    [InlineData("X", 20, 30, 1, DiscountCodeDefinitionProblem.CodeInvalid)]
    [InlineData("NO SPACES", 20, 30, 1, DiscountCodeDefinitionProblem.CodeInvalid)]
    [InlineData("SPRING", 0, 30, 1, DiscountCodeDefinitionProblem.PercentageOutOfRange)]
    [InlineData("SPRING", 101, 30, 1, DiscountCodeDefinitionProblem.PercentageOutOfRange)]
    [InlineData("SPRING", 20, 0, 1, DiscountCodeDefinitionProblem.ValidityInvalid)]
    [InlineData("SPRING", 20, 30, 0, DiscountCodeDefinitionProblem.MaxRedemptionsOutOfRange)]
    public void A_code_needs_a_valid_code_percentage_validity_and_maximum(
        string code,
        int percentage,
        int days,
        int maximum,
        DiscountCodeDefinitionProblem expected) =>
        Assert.Equal(
            expected,
            DiscountCode.Create(
                code,
                percentage,
                From,
                From.AddDays(days),
                maximum,
                null,
                Stored.Clock()).AssertFailure().Is<DiscountCodeErrors.Invalid>().Problem);
}
