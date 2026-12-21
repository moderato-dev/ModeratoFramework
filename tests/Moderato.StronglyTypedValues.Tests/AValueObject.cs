using System.Globalization;
using Moderato.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.StronglyTypedValues.Tests;

/// <summary>
/// A generated value object: <c>Create</c> normalizes and validates into a <c>Result</c> with the specific error,
/// parsing validates the same way, <c>From</c> trusts (ADR-0042).
/// </summary>
public sealed class AValueObject
{
    [Fact]
    public void Create_normalizes_then_validates()
    {
        var created = EmailAddress.Create("  Ada@Example.COM ");

        Assert.True(created.IsSuccess);
        Assert.Equal("ada@example.com", created.Value.Value);
    }

    [Fact]
    public void Create_returns_the_specific_error_for_an_invalid_value()
    {
        var created = Price.Create(1.234m);

        Assert.False(created.IsSuccess);
        Assert.Equal(new InvalidPriceError(1.234m), created.Error);
    }

    [Fact]
    public void TryCreate_gives_the_error_as_a_DomainError_for_generic_code()
    {
        Assert.False(EmailAddress.TryCreate("no-at-sign", out var email, out var error));
        Assert.IsType<InvalidEmailAddressError>(error);
        Assert.True(email.IsDefault);
    }

    [Fact]
    public void TryParse_validates_and_Parse_throws_a_FormatException()
    {
        Assert.True(BirthDate.TryParse("1990-05-17", CultureInfo.InvariantCulture, out var birthDate));
        Assert.Equal(new DateOnly(1990, 5, 17), birthDate.Value);
        Assert.False(BirthDate.TryParse("1850-01-01", CultureInfo.InvariantCulture, out _));
        Assert.False(BirthDate.TryParse("17/05/1990", CultureInfo.InvariantCulture, out _));
        Assert.False(EmailAddress.TryParse(null, CultureInfo.InvariantCulture, out _));
        Assert.Throws<FormatException>(() => Price.Parse("-1", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("1,5", false)]
    [InlineData("1,000.50", false)]
    [InlineData("1.50", true)]
    [InlineData("-1", false)]
    public void Decimal_text_takes_a_sign_and_a_point_but_no_thousands_separator(string text, bool isValid) =>
        Assert.Equal(isValid, Price.TryParse(text, CultureInfo.InvariantCulture, out _));

    [Fact]
    public void Create_and_TryCreate_reject_null_with_an_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => EmailAddress.Create(null!));
        Assert.Throws<ArgumentNullException>(() => EmailAddress.TryCreate(null!, out _, out _));
    }

    [Fact]
    public void Parsing_and_ToString_round_trip_in_the_invariant_culture()
    {
        var price = Price.Create(12.5m).Value;

        Assert.Equal("12.5", price.ToString());
        Assert.Equal(price, Price.Parse(price.ToString(), CultureInfo.GetCultureInfo("nl")));
        Assert.Equal("1990-05-17", BirthDate.From(new DateOnly(1990, 5, 17)).ToString());
    }

    [Fact]
    public void From_trusts_the_value_without_validation()
    {
        var stored = EmailAddress.From("Not Normalized");

        Assert.Equal("Not Normalized", stored.Value);
    }

    [Fact]
    public void Default_holds_an_empty_value_and_equals_From_empty()
    {
        var email = default(EmailAddress);

        Assert.Equal(string.Empty, email.Value);
        Assert.Equal(string.Empty, email.ToString());
        Assert.True(email.IsDefault);
        Assert.Equal(EmailAddress.From(string.Empty), email);
        Assert.True(default(Price).IsDefault);
    }

    [Fact]
    public void Equal_values_are_equal()
    {
        Assert.Equal(EmailAddress.Create("ada@example.com").Value, EmailAddress.Create(" ADA@example.com").Value);
        Assert.Equal(EmailAddress.From("a@b").GetHashCode(), EmailAddress.From("a@b").GetHashCode());
    }
}
