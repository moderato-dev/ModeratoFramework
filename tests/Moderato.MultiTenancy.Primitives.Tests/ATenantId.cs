using System.Text.Json;
using Moderato.StronglyTypedValues;

namespace Moderato.MultiTenancy.Primitives.Tests;

public sealed class ATenantId
{
    [Theory]
    [InlineData("acme")]
    [InlineData("a")]
    [InlineData("acme-europe")]
    [InlineData("tenant42")]
    [InlineData("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47")]
    public void Accepts_lowercase_letters_digits_and_inner_hyphens(string value) =>
        Assert.Equal(value, TenantId.Create(value).Value.Value);

    [Fact]
    public void Accepts_at_most_63_characters() => Assert.True(TenantId.Create(new string('a', 63)).IsSuccess);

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
    public void Rejects_anything_else_with_an_invalid_tenant_id_error(string value) =>
        Assert.IsType<InvalidTenantIdError>(TenantId.Create(value).Error);

    [Fact]
    public void Rejects_more_than_63_characters() => Assert.True(TenantId.Create(new string('a', 64)).IsFailure);

    [Fact]
    public void From_trusts_the_value_without_validation() =>
        Assert.Equal("Not Valid", TenantId.From("Not Valid").Value);

    [Fact]
    public void Is_equal_to_a_tenant_id_with_the_same_value() =>
        Assert.Equal(TenantId.From("acme"), TenantId.Parse("acme", null));

    [Fact]
    public void Formats_as_its_value() => Assert.Equal("acme", TenantId.From("acme").ToString());

    [Fact]
    public void Throws_a_format_exception_when_parsing_an_invalid_value() =>
        Assert.Throws<FormatException>(() => TenantId.Parse("ACME", null));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ACME")]
    public void Does_not_try_parse_an_invalid_value(string? value) =>
        Assert.False(TenantId.TryParse(value, null, out _));

    [Fact]
    public void Try_parses_a_valid_value()
    {
        Assert.True(TenantId.TryParse("acme", null, out var tenantId));
        Assert.Equal(TenantId.From("acme"), tenantId);
    }

    [Fact]
    public void Formats_the_default_as_empty() => Assert.Equal(string.Empty, default(TenantId).ToString());

    [Fact]
    public void Serializes_as_its_value_and_rejects_an_invalid_value_when_deserialized()
    {
        Assert.Equal("\"acme\"", JsonSerializer.Serialize(TenantId.From("acme")));
        _ = Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<TenantId>("\"ACME\""));
    }

    [Fact]
    public void Is_in_the_catalog_of_the_package()
    {
        var visitor = new RecordingVisitor();
        MultiTenancyStronglyTypedValues.Catalog.Accept(visitor);
        Assert.Equal([typeof(TenantId)], visitor.ValueObjects);
    }

    private sealed class RecordingVisitor : IStronglyTypedValueVisitor
    {
        public List<Type> ValueObjects { get; } = [];

        public void VisitId<TId, TValue>(string? owner)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull
        {
        }

        public void VisitValueObject<TValueObject, TValue>()
            where TValueObject : struct, IValueObject<TValueObject, TValue>
            where TValue : notnull => ValueObjects.Add(typeof(TValueObject));
    }
}
