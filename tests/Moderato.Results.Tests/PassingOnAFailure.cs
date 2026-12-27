using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

#pragma warning disable MOD0109 // On purpose: what happens when the build does not stop it.
public sealed class PassingOnAFailure
{
    private static readonly CustomerBlockedError Blocked = new(9);
    private static readonly Result<int, OpenAccountRuleError> Smaller = Blocked;

    [Fact]
    public void Widens_to_a_union_that_lists_more_errors()
    {
        Result<string, OpenAccountError> withValue = Smaller.Failure;
        Result<OpenAccountError> withoutValue = Smaller.Failure;

        Assert.Equal(Blocked, withValue.Error.Value);
        Assert.Equal(Blocked, withoutValue.Error.Value);
    }

    [Fact]
    public void Widens_from_a_single_error()
    {
        Result<ConcurrencyConflictError> saved = new ConcurrencyConflictError();
        Result<int, OpenAccountError> result = saved.Failure;

        Assert.IsType<ConcurrencyConflictError>(result.Error.Value);
    }

    [Fact]
    public void Widens_from_a_union_inside_a_union()
    {
        Result<NestedError> nested = Blocked;
        Result<OpenAccountError> result = nested.Failure;

        Assert.Equal(Blocked, result.Error.Value);
    }

    [Fact]
    public void Keeps_the_same_union()
    {
        Result<string, OpenAccountRuleError> result = Smaller.Failure;

        Assert.Equal(Smaller.Error, result.Error);
    }

    [Fact]
    public void Throws_when_the_union_does_not_list_the_error()
    {
        Result<int, NestedError> nested = new CustomerNotFoundError(9);

        Assert.Throws<ArgumentException>(() =>
        {
            Result<OpenAccountRuleError> result = nested.Failure;
            return result;
        });
    }

    [Fact]
    public void Throws_on_a_success()
    {
        Result<int, OpenAccountRuleError> opened = 1;

        Assert.Throws<InvalidOperationException>(() => opened.Failure);
    }
}
