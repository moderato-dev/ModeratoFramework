using System.Text.Json;

namespace Moderato.MultiTenancy.Primitives.Tests;

public sealed class ATenantSlug
{
    [Theory]
    [InlineData("acme")]
    [InlineData("a")]
    [InlineData("acme-europe")]
    [InlineData("tenant42")]
    public void Accepts_lowercase_letters_digits_and_inner_hyphens(string value) =>
        Assert.Equal(value, TenantSlug.Create(value).Value.Value);

    [Fact]
    public void Accepts_at_most_63_characters() => Assert.True(TenantSlug.Create(new string('a', 63)).IsSuccess);

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Acme")]
    [InlineData("-acme")]
    [InlineData("acme-")]
    [InlineData("acme europe")]
    [InlineData("acme_europe")]
    [InlineData("acmé")]
    [InlineData("acme\n")]
    public void Rejects_anything_else_with_an_invalid_tenant_slug_error(string value) =>
        Assert.IsType<InvalidTenantSlugError>(TenantSlug.Create(value).Error);

    [Fact]
    public void Rejects_more_than_63_characters() => Assert.True(TenantSlug.Create(new string('a', 64)).IsFailure);

    [Fact]
    public void Throws_a_format_exception_when_parsing_an_invalid_value() =>
        Assert.Throws<FormatException>(() => TenantSlug.Parse("ACME", null));

    [Fact]
    public void Formats_as_its_value_and_the_default_as_empty()
    {
        Assert.Equal("acme", TenantSlug.From("acme").ToString());
        Assert.Equal(string.Empty, default(TenantSlug).ToString());
    }

    [Fact]
    public void Serializes_as_its_value_and_rejects_an_invalid_value_when_deserialized()
    {
        Assert.Equal("\"acme\"", JsonSerializer.Serialize(TenantSlug.From("acme")));
        _ = Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<TenantSlug>("\"ACME\""));
    }
}
