using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

public sealed class ADomainError
{
    private sealed record EmptyCodeError() : RuleViolationError(" ");

    [Fact]
    public void Carries_its_code_and_typed_parameters()
    {
        var error = new MaxAccountsReachedError(6, 5);

        Assert.Equal("accounts.max-reached", error.Code);
        Assert.Equal((6, 5), (error.Actual, error.Maximum));
    }

    [Fact]
    public void Requires_a_code() => Assert.Throws<ArgumentException>(() => new EmptyCodeError());

    [Fact]
    public void For_a_concurrency_conflict_is_provided_by_the_framework() =>
        Assert.Equal("concurrency.conflict", new ConcurrencyConflictError().Code);

    [Fact]
    public void For_a_stale_version_is_provided_by_the_framework_with_both_versions()
    {
        var error = new StaleVersionError(Expected: 3, Actual: 5);

        Assert.Equal("concurrency.stale-version", error.Code);
        Assert.Equal((3L, 5L), (error.Expected, error.Actual));
    }
}
