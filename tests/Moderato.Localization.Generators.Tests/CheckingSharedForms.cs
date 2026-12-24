using System.Text.Json;
using Microsoft.CodeAnalysis;

namespace Moderato.Localization.Generators.Tests;

/// <summary>
/// The browser may format the same message (ADR-0045): a form the two sides format differently fails the build.
/// </summary>
public sealed class CheckingSharedForms
{
    private static readonly JsonElement Fixture = JsonElement.Parse(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LocalizationContract", "icu-formatting.json")));

    public static TheoryData<string, string> Forbidden =>
    [
        .. Fixture.GetProperty("forbidden").EnumerateArray().Select(
            form => (
                form.GetProperty("pattern").GetString()!,
                form.GetProperty("form").GetString() == "pound" ? "MODL014" : "MODL013"))
    ];

    public static TheoryData<string> Allowed =>
        [.. Fixture.GetProperty("allowed").EnumerateArray().Select(form => form.GetProperty("pattern").GetString()!)];

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void A_form_the_frontend_formats_differently_fails_the_build(string pattern, string id)
    {
        var diagnostic = RunWith(pattern).Single(id);

        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Theory]
    [MemberData(nameof(Allowed))]
    public void A_form_both_sides_format_alike_is_allowed(string pattern) =>
        Assert.Empty(RunWith(pattern).GeneratorDiagnostics);

    [Theory]
    [InlineData("int", "number")]
    [InlineData("long?", "number")]
    [InlineData("decimal", "number")]
    [InlineData("System.DateOnly", "date")]
    [InlineData("System.DateTimeOffset?", "date")]
    [InlineData("System.TimeOnly", "time")]
    public void MODL013_takes_the_format_from_the_property_of_the_error(string type, string format)
    {
        var diagnostic = RunError(type, "Limit is {limit}").Single("MODL013");

        Assert.Contains(
            $"write {{limit, {format}}}",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
        Assert.Equal("{\"a.b\": \"Limit is {".Length, diagnostic.Location.GetLineSpan().StartLinePosition.Character);
    }

    [Theory]
    [InlineData("string")]
    [InlineData("System.Guid")]
    [InlineData("bool")]
    public void A_property_that_is_no_number_or_date_needs_no_format(string type) =>
        Assert.Empty(RunError(type, "Limit is {limit}").GeneratorDiagnostics);

    [Fact]
    public void MODL013_applies_to_every_use_in_a_translation()
    {
        var run = GeneratorHarness.Run(
            "namespace Banking;",
            (Samples.EnglishPath, """{"a.b": "{n, number}"}"""),
            (Samples.DutchPath, """{"a.b": "{n} van {n}"}"""));

        Assert.Equal(["MODL013", "MODL013"], run.Ids);
        Assert.All(
            run.GeneratorDiagnostics,
            diagnostic => Assert.Equal(Samples.DutchPath, diagnostic.Location.GetLineSpan().Path));
    }

    private static GeneratorRun RunWith(string pattern) =>
        GeneratorHarness.Run(
            "namespace Banking;",
            (Samples.EnglishPath, JsonSerializer.Serialize(new Dictionary<string, string> { ["a.b"] = pattern })));

    private static GeneratorRun RunError(string type, string message) =>
        GeneratorHarness.Run(
            $"public sealed record LimitError({type} Limit) : Moderato.Results.DomainError(\"a.b\");",
            (Samples.EnglishPath, $"{{\"a.b\": \"{message}\"}}"));
}
