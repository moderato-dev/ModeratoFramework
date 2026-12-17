using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

public sealed class ComparingResults
{
    [Fact]
    public void Results_with_equal_values_are_equal()
    {
        Result<int, InvalidAccountNameError> left = 5;
        Result<int, InvalidAccountNameError> right = 5;

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void Results_with_equal_errors_are_equal()
    {
        Result<int, InvalidAccountNameError> left = new InvalidAccountNameError("empty");
        Result<int, InvalidAccountNameError> right = new InvalidAccountNameError("empty");

        Assert.Equal(left, right);
    }

    [Fact]
    public void A_success_never_equals_a_failure()
    {
        Result<int, int> success = Result.Ok(1);
        Result<int, int> failure = Result.Fail(1);

        Assert.NotEqual(success, failure);
        Assert.True(success != failure);
    }

    [Fact]
    public void Results_without_a_value_compare_by_branch_and_error()
    {
        Result<ConcurrencyConflictError> ok = Result.Ok();
        Result<ConcurrencyConflictError> conflict = new ConcurrencyConflictError();

        Assert.Equal(ok, (Result<ConcurrencyConflictError>)Result.Ok());
        Assert.Equal(conflict, (Result<ConcurrencyConflictError>)new ConcurrencyConflictError());
        Assert.NotEqual(ok, conflict);
        Assert.False(ok == conflict);
    }

    [Fact]
    public void Comparing_a_default_result_does_not_throw()
    {
        Assert.Equal(default(Result<int, int>), default);
        Assert.NotEqual(default, (Result<int, int>)Result.Ok(0));
    }
}
