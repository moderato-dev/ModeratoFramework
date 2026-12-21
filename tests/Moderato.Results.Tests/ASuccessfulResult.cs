using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

public sealed class ASuccessfulResult
{
    private readonly Result<int, OpenAccountError> _result = 5;

    [Fact]
    public void Is_a_success()
    {
        Assert.True(_result.IsSuccess);
        Assert.False(_result.IsFailure);
    }

    [Fact]
    public void Exposes_its_value() => Assert.Equal(5, _result.Value);

    [Fact]
    public void Refuses_to_expose_an_error() =>
        Assert.Throws<InvalidOperationException>(() => _result.Error);

    [Fact]
    public void Matches_the_success_branch() =>
        Assert.Equal("ok 5", _result.Match(
            success: value => $"ok {value}",
            failure: _ => "error"
        ));

    [Fact]
    public void Maps_its_value() => Assert.Equal(10, _result.Map(value => value * 2).Value);

    [Fact]
    public void Keeps_its_value_when_the_error_is_mapped() =>
        Assert.Equal(5, _result.MapError(_ => "unused").Value);

    [Fact]
    public void Describes_its_value() => Assert.Equal("Ok(5)", _result.ToString());
}
