using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

public sealed class AResultWithoutAValue
{
    private readonly Result<ConcurrencyConflictError> _success = Result.Ok();
    private readonly Result<ConcurrencyConflictError> _failure = new ConcurrencyConflictError();

    [Fact]
    public void Succeeds_with_Result_Ok()
    {
        Assert.True(_success.IsSuccess);
        Assert.False(_success.IsFailure);
    }

    [Fact]
    public void Fails_with_its_error()
    {
        Assert.True(_failure.IsFailure);
        Assert.False(_failure.IsSuccess);
        Assert.Equal(new ConcurrencyConflictError(), _failure.Error);
    }

    [Fact]
    public void Refuses_to_expose_an_error_on_success() =>
        Assert.Throws<InvalidOperationException>(() => _success.Error);

    [Fact]
    public void Matches_the_branch_it_holds()
    {
        Assert.Equal("ok", _success.Match(
            success: () => "ok",
            failure: error => error.Code
        ));
        Assert.Equal("concurrency.conflict", _failure.Match(
            success: () => "ok",
            failure: error => error.Code
        ));
    }

    [Fact]
    public void Maps_its_error_into_the_use_case_union()
    {
        Result<OpenAccountError> mapped = _failure.MapError(error => (OpenAccountError)error);

        Assert.IsType<ConcurrencyConflictError>(mapped.Error.Value);
        Assert.True(_success.MapError(error => (OpenAccountError)error).IsSuccess);
    }

    [Fact]
    public void Describes_the_branch_it_holds()
    {
        Assert.Equal("Ok", _success.ToString());
        Assert.Equal("Fail(ConcurrencyConflictError { Code = concurrency.conflict })", _failure.ToString());
    }
}
