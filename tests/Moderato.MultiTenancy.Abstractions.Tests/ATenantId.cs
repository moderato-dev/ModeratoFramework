namespace Moderato.MultiTenancy.Abstractions.Tests;

public sealed class ATenantId
{
    [Theory]
    [InlineData("acme")]
    [InlineData("a")]
    [InlineData("acme-europe")]
    [InlineData("tenant42")]
    [InlineData("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47")]
    public void Accepts_lowercase_letters_digits_and_inner_hyphens(string value) => Assert.Equal(value, new TenantId(value).Value);

    [Fact]
    public void Accepts_at_most_63_characters() => Assert.Equal(63, new TenantId(new string('a', 63)).Value.Length);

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
    public void Rejects_anything_else(string value) => Assert.Throws<ArgumentException>(() => new TenantId(value));

    [Fact]
    public void Rejects_more_than_63_characters() => Assert.Throws<ArgumentException>(() => new TenantId(new string('a', 64)));

    [Fact]
    public void Rejects_null() => Assert.Throws<ArgumentNullException>(() => new TenantId(null!));

    [Fact]
    public void Is_equal_to_a_tenant_id_with_the_same_value() => Assert.Equal(new TenantId("acme"), new TenantId("acme"));

    [Fact]
    public void Formats_as_its_value() => Assert.Equal("acme", new TenantId("acme").ToString());

    [Fact]
    public void Parses_a_valid_value() => Assert.Equal(new TenantId("acme"), TenantId.Parse("acme", null));

    [Fact]
    public void Throws_a_format_exception_when_parsing_an_invalid_value() =>
        Assert.Throws<FormatException>(() => TenantId.Parse("ACME", null));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ACME")]
    public void Does_not_try_parse_an_invalid_value(string? value) => Assert.False(TenantId.TryParse(value, null, out _));

    [Fact]
    public void Try_parses_a_valid_value()
    {
        Assert.True(TenantId.TryParse("acme", null, out var tenantId));
        Assert.Equal(new TenantId("acme"), tenantId);
    }

    [Fact]
    public void Formats_the_default_as_empty() => Assert.Equal(string.Empty, default(TenantId).ToString());
}
