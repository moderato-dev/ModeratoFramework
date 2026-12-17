using Microsoft.Net.Http.Headers;

namespace Moderato.AspNetCore.ETags.Tests;

public sealed class TheVersionETag
{
    [Fact]
    public void Is_the_aggregate_version_as_a_strong_quoted_tag()
    {
        var etag = VersionETag.From(42);

        Assert.Equal("\"42\"", etag.ToString());
        Assert.False(etag.IsWeak);
    }

    [Fact]
    public void Refuses_a_negative_version() => Assert.Throws<ArgumentOutOfRangeException>(() => VersionETag.From(-1));

    [Theory]
    [InlineData("\"0\"", 0)]
    [InlineData("\"42\"", 42)]
    [InlineData("\"9223372036854775807\"", long.MaxValue)]
    public void Reads_back_a_version_it_formatted(string value, long expected)
    {
        Assert.True(VersionETag.TryParse(value, out var version));
        Assert.Equal(expected, version);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("W/\"42\"")]
    [InlineData("*")]
    [InlineData("\"-1\"")]
    [InlineData("\"+1\"")]
    [InlineData("\" 1\"")]
    [InlineData("\"abc\"")]
    [InlineData("\"\"")]
    [InlineData("\"1\", \"2\"")]
    [InlineData("\"9223372036854775808\"")]
    [InlineData("")]
    public void Reads_nothing_else_as_a_version(string value) => Assert.False(VersionETag.TryParse(value, out _));

    [Fact]
    public void Formats_with_the_header_type_of_ASP_NET_Core()
    {
        EntityTagHeaderValue etag = VersionETag.From(7);

        Assert.Equal(new EntityTagHeaderValue("\"7\""), etag);
    }
}
