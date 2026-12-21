using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Tests;

/// <summary>
/// The ICU parser is shared with the generator (linked source): these cases hold for build-time checks too.
/// </summary>
public sealed class ParsingAMessage
{
    [Theory]
    [InlineData("Plain text", new string[0])]
    [InlineData("At most {maximum} accounts; you have {actual}.", new[] { "maximum", "actual" })]
    [InlineData("{n, number} and {n, number, integer} and {p, number, percent}", new[] { "n", "p" })]
    [InlineData("{d, date} {d, date, short} {t, time, full}", new[] { "d", "t" })]
    [InlineData("{count, plural, =0 {none} one {# item} other {# items of {owner}}}", new[] { "count", "owner" })]
    [InlineData("{place, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}", new[] { "place" })]
    [InlineData(
        "{reason, select, empty {Required.} tooLong {Too long.} other {Invalid {name}.}}",
        new[] { "reason", "name" })]
    [InlineData("{count, plural, offset:1 one {you} other {you and # others}}", new[] { "count" })]
    [InlineData("It''s '{literal}' text", new string[0])]
    public void Valid_message_lists_its_placeholders_in_order_of_appearance(string pattern, string[] placeholders)
    {
        var result = IcuParser.Parse(pattern);

        Assert.Null(result.Error);
        Assert.Equal(placeholders, result.Message!.ArgumentNames);
    }

    [Theory]
    [InlineData("Unclosed {name", 14, "Expected ',' or '}'")]
    [InlineData("Stray } brace", 6, "Unmatched '}'")]
    [InlineData("{}", 1, "Expected a placeholder name")]
    [InlineData("{n, spellout}", 4, "Unsupported argument type 'spellout'")]
    [InlineData("{n, number, ::currency/EUR}", 12, "Unsupported number style")]
    [InlineData("{d, date, yyyy}", 10, "Unsupported date style 'yyyy'")]
    [InlineData("{n, plural, one {x}}", 0, "needs an 'other' case")]
    [InlineData("{n, plural, single {x} other {y}}", 12, "Unknown plural category 'single'")]
    [InlineData("{n, plural, one {x} one {y} other {z}}", 20, "Duplicate case 'one'")]
    [InlineData("{s, select, a {x} other {y}", 27, "Expected a case or '}'")]
    [InlineData("{s, select, a x other {y}}", 14, "Expected '{'")]
    [InlineData("{n, plural, =x {y} other {z}}", 13, "Expected a number after '='")]
    public void Invalid_message_reports_the_reason_and_position(string pattern, int position, string reason)
    {
        var result = IcuParser.Parse(pattern);

        Assert.Null(result.Message);
        Assert.NotNull(result.Error);
        Assert.Equal(position, result.Error.Position);
        Assert.Contains(reason, result.Error.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Nesting_deeper_than_the_limit_is_rejected_instead_of_overflowing_the_stack()
    {
        var pattern = string.Concat(
            Enumerable.Repeat("{s, select, other {", IcuParser.MaxDepth + 1)) + "x" + new string(
            '}',
            2 * (IcuParser.MaxDepth + 1));

        var result = IcuParser.Parse(pattern);

        Assert.Contains("Nested deeper than", result.Error!.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Parsing_does_not_depend_on_the_current_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            var result = IcuParser.Parse("{INDEX, plural, offset:1.5 =1.5 {x} other {y}}");

            Assert.Null(result.Error);
            Assert.Equal(["INDEX"], result.Message!.ArgumentNames);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
