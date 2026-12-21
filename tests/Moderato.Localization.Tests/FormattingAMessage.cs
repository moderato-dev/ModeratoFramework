using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Tests;

/// <summary>
/// Backend-only behaviour; the vectors both stacks share are in <see cref="FormattingTheSharedCases"/>. The differences
/// with FormatJS are listed in ADR-0045.
/// </summary>
public sealed class FormattingAMessage
{
    // .NET (ICU globalization) groups French numbers with a narrow no-break space.
    private const string FrenchGroup = "\u202F";

    [Theory]
    [InlineData("en", "1,234,567")]
    [InlineData("nl", "1.234.567")]
    [InlineData("fr", "1" + FrenchGroup + "234" + FrenchGroup + "567")]
    public void Simple_placeholder_with_a_number_uses_the_number_format_of_the_culture(
        string culture,
        string expected) =>
        Assert.Equal(expected, Format(culture, "{n}", ("n", 1234567)));

    [Fact]
    public void Number_accepts_decimal()
    {
        Assert.Equal("1.234,5", Format("nl", "{n, number}", ("n", 1234.5m)));
    }

    [Fact]
    public void Percent_number_style_puts_a_plain_space_before_the_French_percent_sign()
    {
        Assert.Equal("25 %", Format("fr", "{p, number, percent}", ("p", 0.25)));
    }

    [Fact]
    public void Date_accepts_DateOnly()
    {
        Assert.Equal("10-12-2026", Format("nl", "{d, date}", ("d", new DateOnly(2026, 12, 10))));
    }

    [Fact]
    public void Pound_sign_in_a_select_nested_in_a_plural_is_the_plural_number()
    {
        Assert.Equal(
            "3 accounts",
            Format("en", "{n, plural, other {{kind, select, other {# accounts}}}}", ("n", 3), ("kind", "x")));
    }

    [Fact]
    public void Missing_argument_is_shown_as_its_placeholder()
    {
        Assert.Equal(
            "Hello {name}, you have {n} items",
            Format("en", "Hello {name}, you have {n, number} {n, plural, one {item} other {items}}"));
    }

    [Fact]
    public void Formatting_ignores_the_current_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");

            Assert.Equal("1,234.5", Format("en", "{n, number}", ("n", 1234.5)));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static string Format(string culture, string pattern, params (string Name, object? Value)[] arguments)
    {
        var parsed = IcuParser.Parse(pattern);
        Assert.Null(parsed.Error);
        var values = arguments.ToDictionary(
            argument => argument.Name,
            argument => argument.Value,
            StringComparer.Ordinal);
        return IcuFormatter.Format(parsed.Message!, values, CultureInfo.GetCultureInfo(culture));
    }
}
