using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

/// <summary><see cref="DomainError.From{TError}"/>: one generic read for ProblemDetails and logging.</summary>
public sealed class ReadingAnErrorAsADomainError
{
    [Fact]
    public void Returns_a_plain_error_as_is()
    {
        var error = new CustomerBlockedError(7);

        Assert.Same(error, DomainError.From(error));
    }

    [Fact]
    public void Unwraps_a_union_case()
    {
        var error = new CustomerNotFoundError(9);

        Assert.Same(error, DomainError.From((OpenAccountError)error));
    }

    [Fact]
    public void Unwraps_a_union_nested_in_a_union()
    {
        var error = new CustomerBlockedError(7);

        Assert.Same(error, DomainError.From((NestedError)(OpenAccountRuleError)error));
    }

    [Fact]
    public void Refuses_an_error_that_is_not_a_domain_error()
    {
        Assert.Throws<ArgumentException>(() => DomainError.From(new NotADomainError("x")));
        Assert.Throws<ArgumentException>(() => DomainError.From((NotADomainUnion)new NotADomainError("x")));
    }

    [Fact]
    public void Refuses_an_empty_union() =>
        Assert.Throws<ArgumentException>(() => DomainError.From(default(OpenAccountError)));
}
