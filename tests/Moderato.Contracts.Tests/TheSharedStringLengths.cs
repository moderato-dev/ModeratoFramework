using Xunit;

namespace Moderato.Contracts.Tests;

public sealed class TheSharedStringLengths
{
    [Theory]
    [InlineData(StringLengths.Code, 64)]
    [InlineData(StringLengths.Name, 128)]
    [InlineData(StringLengths.Email, 256)]
    [InlineData(StringLengths.Description, 2000)]
    [InlineData(StringLengths.Url, 2048)]
    public void Bound_each_kind_of_text(int length, int expected) => Assert.Equal(expected, length);

    [Fact]
    public void Default_an_unconfigured_string_to_the_email_length() =>
        Assert.Equal(StringLengths.Email, StringLengths.Default);
}
