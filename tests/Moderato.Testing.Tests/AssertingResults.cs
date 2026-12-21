using Moderato.Results;
using Moderato.Testing.Tests.Fixtures;
using Xunit;
using Xunit.Sdk;

namespace Moderato.Testing.Tests;

public sealed class AssertingResults
{
    private static Result<string, OpenAccountError> Opened() => "account-1";

    private static Result<string, OpenAccountError> LimitReached() =>
        (OpenAccountError)new MaxAccountsReachedError(6, 5);

    private static Result<string, MaxAccountsReachedError> LimitReachedWithoutUnion() =>
        new MaxAccountsReachedError(6, 5);

    private static Result<string, NestedError> LimitReachedNested() =>
        (NestedError)(OpenAccountRuleError)new MaxAccountsReachedError(6, 5);

    private static Result<OpenAccountError> SavedWithoutValue() => Result.Ok();

    private static Result<OpenAccountError> SaveRefused() => (OpenAccountError)new CustomerBlockedError(7);

    [Fact]
    public void A_success_returns_its_value()
    {
        var accountId = Opened().AssertSuccess();

        Assert.Equal("account-1", accountId);
    }

    [Fact]
    public void A_failure_is_not_a_success_and_the_message_shows_the_actual_error()
    {
        var exception = Assert.ThrowsAny<XunitException>(() => LimitReached().AssertSuccess());

        Assert.Contains("MaxAccountsReachedError", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Maximum = 5", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_result_without_value_passes_as_a_success() => SavedWithoutValue().AssertSuccess();

    [Fact]
    public void A_result_without_value_fails_as_a_success_with_the_actual_error()
    {
        var exception = Assert.ThrowsAny<XunitException>(() => SaveRefused().AssertSuccess());

        Assert.Contains("CustomerBlockedError", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_returns_the_expected_case_out_of_the_union()
    {
        var error = LimitReached().AssertFailure().Is<MaxAccountsReachedError>();

        Assert.Equal(6, error.Actual);
        Assert.Equal(5, error.Maximum);
    }

    [Fact]
    public void A_failure_returns_the_expected_case_when_the_error_type_is_the_case_itself()
    {
        var error = LimitReachedWithoutUnion().AssertFailure().Is<MaxAccountsReachedError>();

        Assert.Equal(6, error.Actual);
    }

    [Fact]
    public void A_failure_returns_the_expected_case_out_of_a_union_in_a_union()
    {
        var error = LimitReachedNested().AssertFailure().Is<MaxAccountsReachedError>();

        Assert.Equal(5, error.Maximum);
    }

    [Fact]
    public void A_failure_with_another_case_shows_expected_and_actual_case()
    {
        var exception = Assert.ThrowsAny<XunitException>(
            () => LimitReached().AssertFailure().Is<CustomerBlockedError>());

        Assert.Contains("CustomerBlockedError", exception.Message, StringComparison.Ordinal);
        Assert.Contains("MaxAccountsReachedError", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_success_is_not_a_failure()
    {
        var exception = Assert.ThrowsAny<XunitException>(() => Opened().AssertFailure());

        Assert.Contains("account-1", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_result_without_value_returns_the_expected_failure_case()
    {
        var error = SaveRefused().AssertFailure().Is<CustomerBlockedError>();

        Assert.Equal(7, error.CustomerId);
    }

    [Fact]
    public void A_result_without_value_with_another_case_fails()
    {
        var exception = Assert.ThrowsAny<XunitException>(
            () => SaveRefused().AssertFailure().Is<MaxAccountsReachedError>());

        Assert.Contains("CustomerBlockedError", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_result_without_value_that_succeeded_is_not_a_failure() =>
        Assert.ThrowsAny<XunitException>(() => SavedWithoutValue().AssertFailure().Is<CustomerBlockedError>());
}
