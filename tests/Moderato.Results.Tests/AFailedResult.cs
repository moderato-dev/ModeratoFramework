using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

public sealed class AFailedResult
{
    private readonly Result<int, OpenAccountError> _result = (OpenAccountError)new CustomerNotFoundError(9);

    [Fact]
    public void Is_a_failure()
    {
        Assert.True(_result.IsFailure);
        Assert.False(_result.IsSuccess);
    }

    [Fact]
    public void Exposes_its_error() =>
        Assert.Equal(new CustomerNotFoundError(9), Assert.IsType<CustomerNotFoundError>(_result.Error.Value));

    [Fact]
    public void Refuses_to_expose_a_value() =>
        Assert.Throws<InvalidOperationException>(() => _result.Value);

    [Fact]
    public void Matches_the_error_branch() =>
        Assert.Equal("customers.not-found", _result.Match(
            success: _ => "ok",
            failure: error => DomainError.From(error).Code
        ));

    [Fact]
    public void Keeps_its_error_and_skips_the_mapping_when_the_value_is_mapped()
    {
        var mapped = _result.Map<int>(_ => throw new InvalidOperationException("must not run"));

        Assert.IsType<CustomerNotFoundError>(mapped.Error.Value);
    }

    [Fact]
    public void Maps_its_error() =>
        Assert.Equal("customers.not-found", _result.MapError(error => DomainError.From(error).Code).Error);

    [Fact]
    public void Describes_the_union_case_it_holds() =>
        Assert.Equal("Fail(CustomerNotFoundError { Code = customers.not-found, CustomerId = 9 })", _result.ToString());
}
