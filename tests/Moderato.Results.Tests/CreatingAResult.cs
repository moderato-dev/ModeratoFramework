using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

public sealed class CreatingAResult
{
    [Fact]
    public void A_value_converts_implicitly()
    {
        Result<string, OpenAccountError> result = "Savings";

        Assert.Equal("Savings", result.Value);
    }

    [Fact]
    public void A_single_error_converts_implicitly()
    {
        Result<string, InvalidAccountNameError> result = new InvalidAccountNameError("empty");

        Assert.Equal(new InvalidAccountNameError("empty"), result.Error);
    }

    [Fact]
    public void A_union_case_needs_one_cast_to_its_union()
    {
        Result<string, OpenAccountRuleError> result = (OpenAccountRuleError)new CustomerBlockedError(7);

        Assert.IsType<CustomerBlockedError>(result.Error.Value);
    }

    [Fact]
    public void A_rule_union_widens_to_the_use_case_union_with_one_cast()
    {
        OpenAccountRuleError rule = new MaxAccountsReachedError(6, 5);

        Result<string, OpenAccountError> result = (OpenAccountError)rule;

        Assert.Equal(new MaxAccountsReachedError(6, 5), result.Error.Value);
    }

    [Fact]
    public void Result_Ok_and_Result_Fail_convert_to_any_matching_result()
    {
        Result<int, OpenAccountError> ok = Result.Ok(5);
        Result<int, OpenAccountError> fail = Result.Fail((OpenAccountError)new CustomerNotFoundError(9));

        Assert.Equal(5, ok.Value);
        Assert.IsType<CustomerNotFoundError>(fail.Error.Value);
    }

    [Fact]
    public void A_value_typed_as_an_interface_converts_through_Result_Ok()
    {
        // C# ignores user-defined conversions from interfaces; the marker carries the value instead.
        IReadOnlyList<int> values = [1, 2];

        Result<IReadOnlyList<int>, OpenAccountError> result = Result.Ok(values);

        Assert.Same(values, result.Value);
    }

    [Fact]
    public void A_null_error_is_refused() =>
        Assert.Throws<ArgumentNullException>(
            () => (Result<int, InvalidAccountNameError>)(InvalidAccountNameError)null!);

    [Fact]
    public void An_empty_union_error_is_refused()
    {
        Assert.Throws<ArgumentException>(() => (Result<int, OpenAccountError>)default(OpenAccountError));
        Assert.Throws<ArgumentException>(() => (Result<OpenAccountError>)default(OpenAccountError));
    }
}
