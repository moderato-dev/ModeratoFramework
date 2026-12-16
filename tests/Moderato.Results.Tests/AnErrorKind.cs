using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

/// <summary>Error kinds: the boundary-free base of every specific error; a boundary maps the kind, not each error.</summary>
public sealed class AnErrorKind
{
    public static TheoryData<DomainError, Type> SpecificErrors => new()
    {
        { new CustomerNotFoundError(7), typeof(NotFound) },
        { new UnknownBranchError("XYZ"), typeof(InvalidReference) },
        { new AccountClosedError(3), typeof(StateConflict) },
        { new MaxAccountsReachedError(6, 5), typeof(RuleViolation) },
        { new InvalidAccountNameError("empty"), typeof(Invalid) },
        { new ConcurrencyConflictError(), typeof(Concurrency) },
    };

    [Theory]
    [MemberData(nameof(SpecificErrors))]
    public void Is_the_base_a_specific_error_inherits(DomainError error, Type kind) =>
        Assert.IsAssignableFrom(kind, error);

    [Fact]
    public void Keeps_the_code_of_the_specific_error() =>
        Assert.Equal("accounts.max-reached", new MaxAccountsReachedError(6, 5).Code);

    [Fact]
    public void Of_both_framework_concurrency_errors_is_Concurrency()
    {
        Assert.IsAssignableFrom<Concurrency>(new ConcurrencyConflictError());
        Assert.IsAssignableFrom<Concurrency>(new StaleVersionError(Expected: 3, Actual: 5));
    }

    [Fact]
    public void Is_found_through_a_union_with_DomainError_From()
    {
        OpenAccountError error = new CustomerNotFoundError(7);

        Assert.IsAssignableFrom<NotFound>(DomainError.From(error));
    }
}
