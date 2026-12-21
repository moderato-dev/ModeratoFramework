using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

/// <summary><c>default</c> is neither success nor failure: every read throws, so it cannot pass as a success.</summary>
public sealed class ADefaultResult
{
    private static Result<int, OpenAccountError> Default => default;
    private static Result<ConcurrencyConflictError> ErrorOnly => default;

    [Fact]
    public void Is_not_a_success() => Assert.Throws<InvalidOperationException>(() => Default.IsSuccess);

    [Fact]
    public void Is_not_a_failure() => Assert.Throws<InvalidOperationException>(() => Default.IsFailure);

    [Fact]
    public void Has_no_value() => Assert.Throws<InvalidOperationException>(() => Default.Value);

    [Fact]
    public void Has_no_error() => Assert.Throws<InvalidOperationException>(() => Default.Error);

    [Fact]
    public void Cannot_be_matched() => Assert.Throws<InvalidOperationException>(() => Default.Match(
        success: _ => 1,
        failure: _ => 2
    ));

    [Fact]
    public void Cannot_be_mapped()
    {
        Assert.Throws<InvalidOperationException>(() => Default.Map(value => value));
        Assert.Throws<InvalidOperationException>(() => Default.MapError(error => error));
    }

    [Fact]
    public void Describes_itself_as_default() => Assert.Equal("default", Default.ToString());

    [Fact]
    public void Without_a_value_is_neither_success_nor_failure_either()
    {
        Assert.Throws<InvalidOperationException>(() => ErrorOnly.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => ErrorOnly.IsFailure);
        Assert.Throws<InvalidOperationException>(() => ErrorOnly.Error);
        Assert.Throws<InvalidOperationException>(() => ErrorOnly.Match(
            success: () => 1,
            failure: _ => 2
        ));
        Assert.Throws<InvalidOperationException>(() => ErrorOnly.MapError(error => error));
        Assert.Equal("default", ErrorOnly.ToString());
    }
}
