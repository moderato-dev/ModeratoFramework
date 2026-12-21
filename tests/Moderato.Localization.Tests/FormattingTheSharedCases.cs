using System.Text.Json;
using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Tests;

/// <summary>
/// The vectors in tests/Shared/LocalizationContract/icu-formatting.json, also run by @moderato-dev/i18n (FormatJS): a
/// message formats identically in a ProblemDetails detail and in the browser.
/// </summary>
public sealed class FormattingTheSharedCases
{
    private static readonly JsonElement Fixture = Load();

    public static TheoryData<string> Cases =>
        [.. Fixture.GetProperty("cases").EnumerateArray().Select(@case => @case.GetProperty("name").GetString()!)];

    public static TheoryData<string> InvalidPatterns =>
        [.. Fixture.GetProperty("invalid").EnumerateArray().Select(pattern => pattern.GetString()!)];

    [Theory]
    [MemberData(nameof(Cases))]
    public void Formats_like_the_frontend(string name)
    {
        var @case = Fixture.GetProperty("cases").EnumerateArray().Single(
            candidate => candidate.GetProperty("name").GetString() == name);
        var parsed = IcuParser.Parse(@case.GetProperty("pattern").GetString()!);
        Assert.Null(parsed.Error);
        var values = @case.GetProperty("values").EnumerateObject().ToDictionary(
            value => value.Name,
            value => ToValue(value.Value),
            StringComparer.Ordinal);

        var text = IcuFormatter.Format(
            parsed.Message!,
            values,
            CultureInfo.GetCultureInfo(@case.GetProperty("locale").GetString()!));

        Assert.Equal(@case.GetProperty("expected").GetString(), text);
    }

    [Theory]
    [MemberData(nameof(InvalidPatterns))]
    public void Rejects_what_the_frontend_rejects(string pattern) =>
        Assert.NotNull(IcuParser.Parse(pattern).Error);

    /// <summary>
    /// JSON number, string, boolean, null; <c>{"date": ISO-8601}</c> is a date in UTC (the fixture's time zone).
    /// </summary>
    private static object? ToValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number when value.TryGetInt64(out var integer) => integer,
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Object => DateTimeOffset.Parse(
            value.GetProperty("date").GetString()!,
            CultureInfo.InvariantCulture).ToUniversalTime(),
        _ => null,
    };

    private static JsonElement Load() =>
        JsonElement.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LocalizationContract", "icu-formatting.json")));
}
