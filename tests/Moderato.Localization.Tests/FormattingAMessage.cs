using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Tests;

public sealed class FormattingAMessage
{
    // .NET (ICU globalization) groups French numbers with a narrow no-break space.
    private const string FrenchGroup = " ";

    [Fact]
    public void Simple_placeholders_are_replaced_by_their_values()
    {
        var text = Format("en", "At most {maximum} accounts; you have {actual}.", ("maximum", 5), ("actual", 6));

        Assert.Equal("At most 5 accounts; you have 6.", text);
    }

    [Theory]
    [InlineData("en", "1,234,567")]
    [InlineData("nl", "1.234.567")]
    [InlineData("fr", "1" + FrenchGroup + "234" + FrenchGroup + "567")]
    public void Simple_placeholder_with_a_number_uses_the_number_format_of_the_culture(string culture, string expected) =>
        Assert.Equal(expected, Format(culture, "{n}", ("n", 1234567)));

    [Theory]
    [InlineData("en", "1,234.5")]
    [InlineData("nl", "1.234,5")]
    [InlineData("fr", "1" + FrenchGroup + "234,5")]
    public void Number_shows_grouping_and_up_to_three_decimals(string culture, string expected) =>
        Assert.Equal(expected, Format(culture, "{n, number}", ("n", 1234.5m)));

    [Theory]
    [InlineData("en", "3")]
    [InlineData("nl", "3")]
    public void Integer_number_style_rounds(string culture, string expected) =>
        Assert.Equal(expected, Format(culture, "{n, number, integer}", ("n", 2.6)));

    [Theory]
    [InlineData("en", "25%")]
    [InlineData("nl", "25%")]
    [InlineData("fr", "25 %")] // .NET puts a plain space before the French percent sign.
    public void Percent_number_style_multiplies_by_hundred(string culture, string expected) =>
        Assert.Equal(expected, Format(culture, "{p, number, percent}", ("p", 0.25)));

    [Theory]
    [InlineData("en", "{d, date}", "12/10/2026")]
    [InlineData("nl", "{d, date}", "10-12-2026")]
    [InlineData("fr", "{d, date, short}", "10/12/2026")]
    [InlineData("en", "{d, date, long}", "Thursday, December 10, 2026")]
    [InlineData("nl", "{d, date, full}", "donderdag 10 december 2026")]
    [InlineData("fr", "{d, date, long}", "jeudi 10 décembre 2026")]
    [InlineData("nl", "{d, time, short}", "14:30")]
    [InlineData("fr", "{d, time}", "14:30:15")]
    public void Date_and_time_use_the_patterns_of_the_culture(string culture, string pattern, string expected) =>
        Assert.Equal(expected, Format(culture, pattern, ("d", new DateTimeOffset(2026, 12, 10, 14, 30, 15, TimeSpan.Zero))));

    [Fact]
    public void Date_accepts_DateOnly()
    {
        Assert.Equal("10-12-2026", Format("nl", "{d, date}", ("d", new DateOnly(2026, 12, 10))));
    }

    [Theory]
    [InlineData("en", 0, "no accounts")]
    [InlineData("en", 1, "1 account")]
    [InlineData("en", 2, "2 accounts")]
    [InlineData("en", 1.5, "1.5 accounts")]
    [InlineData("en", 1000, "1,000 accounts")]
    [InlineData("nl", 1, "1 account")]
    [InlineData("nl", 1.5, "1,5 accounts")]
    [InlineData("de", 1, "1 account")]
    public void Plural_picks_the_exact_match_then_the_category(string culture, double count, string expected) =>
        Assert.Equal(expected, Format(culture, "{n, plural, =0 {no accounts} one {# account} other {# accounts}}", ("n", count)));

    [Theory]
    [InlineData(0, "0 compte")]
    [InlineData(1, "1 compte")]
    [InlineData(1.5, "1,5 compte")]
    [InlineData(2, "2 comptes")]
    [InlineData(1000000, "1" + FrenchGroup + "000" + FrenchGroup + "000 de comptes")]
    public void French_plural_treats_zero_and_fractions_below_two_as_one(double count, string expected) =>
        Assert.Equal(expected, Format("fr", "{n, plural, one {# compte} many {# de comptes} other {# comptes}}", ("n", count)));

    [Theory]
    [InlineData(0, "nobody")]
    [InlineData(1, "you")]
    [InlineData(2, "you and 1 other")]
    [InlineData(3, "you and 2 others")]
    public void Plural_offset_shifts_the_category_and_the_pound_sign_but_not_exact_matches(int count, string expected) =>
        Assert.Equal(expected, Format("en", "{n, plural, offset:1 =0 {nobody} =1 {you} one {you and # other} other {you and # others}}", ("n", count)));

    [Theory]
    [InlineData(1, "1st")]
    [InlineData(2, "2nd")]
    [InlineData(3, "3rd")]
    [InlineData(4, "4th")]
    [InlineData(11, "11th")]
    [InlineData(12, "12th")]
    [InlineData(13, "13th")]
    [InlineData(21, "21st")]
    [InlineData(22, "22nd")]
    [InlineData(23, "23rd")]
    [InlineData(111, "111th")]
    public void English_selectordinal_uses_the_ordinal_categories(int place, string expected) =>
        Assert.Equal(expected, Format("en", "{p, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}", ("p", place)));

    [Theory]
    [InlineData("nl", 1, "1e")]
    [InlineData("fr", 1, "1er")]
    [InlineData("fr", 2, "2e")]
    public void Dutch_and_French_selectordinal(string culture, int place, string expected) =>
        Assert.Equal(expected, Format(culture, "{p, selectordinal, one {#er} other {#e}}", ("p", place)));

    [Theory]
    [InlineData("empty", "The account name is required.")]
    [InlineData("too-long", "The account name is too long.")]
    [InlineData("anything-else", "The account name is not valid.")]
    public void Select_picks_the_matching_case_or_other(string reason, string expected) =>
        Assert.Equal(expected, Format(
            "en",
            "{reason, select, empty {The account name is required.} too-long {The account name is too long.} other {The account name is not valid.}}",
            ("reason", reason)));

    [Theory]
    [InlineData("female", 1, "She has 1 account.")]
    [InlineData("female", 3, "She has 3 accounts.")]
    [InlineData("other", 3, "They have 3 accounts.")]
    public void Select_and_plural_nest(string gender, int count, string expected) =>
        Assert.Equal(expected, Format(
            "en",
            "{gender, select, female {She has {n, plural, one {# account} other {# accounts}}.} other {They have {n, plural, one {# account} other {# accounts}}.}}",
            ("gender", gender),
            ("n", count)));

    [Fact]
    public void Pound_sign_in_a_select_nested_in_a_plural_is_the_plural_number()
    {
        Assert.Equal("3 accounts", Format("en", "{n, plural, other {{kind, select, other {# accounts}}}}", ("n", 3), ("kind", "x")));
    }

    [Theory]
    [InlineData("It''s fine", "It's fine")]
    [InlineData("don't", "don't")]
    [InlineData("'{literal}' braces", "{literal} braces")]
    [InlineData("'{'quoted''s'}'", "{quoted's}")]
    [InlineData("{n, plural, other {'#' is #}}", "# is 3")]
    [InlineData("# outside a plural", "# outside a plural")]
    public void Apostrophes_escape_syntax_characters(string pattern, string expected) =>
        Assert.Equal(expected, Format("en", pattern, ("n", 3)));

    [Fact]
    public void Missing_argument_is_shown_as_its_placeholder()
    {
        Assert.Equal("Hello {name}, you have {n} items", Format("en", "Hello {name}, you have {n, number} {n, plural, one {item} other {items}}"));
    }

    [Fact]
    public void Null_argument_is_shown_as_empty_text()
    {
        Assert.Equal("Hello !", Format("en", "Hello {name}!", ("name", null)));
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
        var values = arguments.ToDictionary(argument => argument.Name, argument => argument.Value, StringComparer.Ordinal);
        return IcuFormatter.Format(parsed.Message!, values, CultureInfo.GetCultureInfo(culture));
    }
}
