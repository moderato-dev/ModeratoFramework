using System.Diagnostics.CodeAnalysis;
using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

#pragma warning disable MOD0109 // On purpose: what happens when the build does not stop it.
public sealed class ReturningAnError
{
    private static readonly CustomerBlockedError Blocked = new(9);

    [Fact]
    public void Becomes_the_union_of_a_result_with_a_value()
    {
        Assert.Equal(Blocked, WithValue().Error.Value);

        static Result<int, OpenAccountRuleError> WithValue() => Blocked;
    }

    [Fact]
    public void Becomes_the_union_of_a_result_without_a_value()
    {
        Assert.Equal(Blocked, WithoutValue().Error.Value);

        static Result<OpenAccountRuleError> WithoutValue() => Blocked;
    }

    [Fact]
    public async Task Becomes_the_union_in_an_async_method()
    {
        var result = await OpenAsync();

        Assert.Equal(Blocked, result.Error.Value);

        static async Task<Result<int, OpenAccountRuleError>> OpenAsync()
        {
            await Task.Yield();
            return Blocked;
        }
    }

    [Fact]
    public void Stays_itself_as_the_single_error_type()
    {
        Result<CustomerBlockedError> result = Blocked;

        Assert.Same(Blocked, result.Error);
    }

    [Fact]
    public void Finds_its_case_in_a_union_inside_the_union()
    {
        Result<NestedError> result = Blocked;

        Assert.Equal(Blocked, Assert.IsType<OpenAccountRuleError>(result.Error.Value).Value);
    }

    [Fact]
    public void Takes_the_nearest_case_when_the_union_lists_a_base_error()
    {
        Result<BaseCaseError> exact = Blocked;
        Result<BaseCaseError> byBase = new MaxAccountsReachedError(6, 5);

        Assert.Equal(Blocked, exact.Error.Value);
        Assert.IsType<MaxAccountsReachedError>(byBase.Error.Value);
    }

    [Fact]
    public void Throws_when_the_union_does_not_list_it()
    {
        var thrown = Assert.Throws<ArgumentException>(() =>
        {
            Result<OpenAccountRuleError> result = Unlisted();
            return result;
        });

        Assert.StartsWith(
            "AccountClosedError is not an error of OpenAccountRuleError.",
            thrown.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Throws_when_it_is_not_the_single_error_type() => Assert.Throws<ArgumentException>(() =>
    {
        Result<int, CustomerBlockedError> result = Unlisted();
        return result;
    });

    [Fact]
    public void Throws_on_null() => Assert.Throws<ArgumentNullException>(() =>
    {
        Result<OpenAccountRuleError> result = (DomainError)null!;
        return result;
    });

    [SuppressMessage("Performance", "CA1859", Justification = "The type hides which error it is.")]
    private static DomainError Unlisted() => new AccountClosedError(1);
}
