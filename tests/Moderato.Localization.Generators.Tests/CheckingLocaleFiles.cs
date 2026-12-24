using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.Localization.Generators.Tests;

/// <summary>Every locale file is valid flat JSON with valid ICU; translations match the base-language file.</summary>
public sealed class CheckingLocaleFiles
{
    [Fact]
    public void MODL005_invalid_icu_reports_reason_line_and_column()
    {
        var run = GeneratorHarness.Run(
            "namespace Banking;",
            (Samples.EnglishPath, "{\n  \"a.b\": \"ok\",\n  \"a.c\": \"Broken {name\"\n}"));

        var diagnostic = run.Single("MODL005");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(Samples.EnglishPath, diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(new LinePosition(2, 22), diagnostic.Location.GetLineSpan().StartLinePosition);
        Assert.Contains(
            "Expected ',' or '}'",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }

    [Fact]
    public void MODL005_position_accounts_for_json_escapes()
    {
        var run = GeneratorHarness.Run(
            "namespace Banking;",
            (Samples.EnglishPath, "{\n  \"a.b\": \"ok\",\n  \"a.c\": \"Say \\\"hi\\\" \\u007Bname\"\n}"));

        Assert.Equal(new LinePosition(2, 31), run.Single("MODL005").Location.GetLineSpan().StartLinePosition);
    }

    [Fact]
    public void MODL005_applies_to_translations_too()
    {
        var run = Samples.Run(dutch: Samples.Dutch.Replace("{accountName}", "{accountName", StringComparison.Ordinal));

        Assert.Equal(Samples.DutchPath, run.Single("MODL005").Location.GetLineSpan().Path);
    }

    [Fact]
    public void MODL006_translation_key_that_is_not_in_the_base_file()
    {
        var run = Samples.Run(
            dutch: Samples.Dutch.Replace("{\n", "{\n  \"accounts.extra\": \"Extra\",\n", StringComparison.Ordinal));

        var diagnostic = run.Single("MODL006");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(Samples.DutchPath, diagnostic.Location.GetLineSpan().Path);
        Assert.Contains(
            "'accounts.extra'",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }

    [Fact]
    public void MODL007_base_key_without_translation_is_a_warning()
    {
        var run = Samples.Run(
            dutch: """
                { "accounts.max-reached": "Max {maximum, number} {actual, number}", "accounts.name-invalid": "{reason, select, other {x}}" }
                """);

        var diagnostic = run.Single("MODL007");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(Samples.EnglishPath, diagnostic.Location.GetLineSpan().Path);
        Assert.Contains(
            "'audit.accounts.opened'",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
        Assert.Contains("'nl'", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void Regional_file_overrides_only_some_keys()
    {
        var run = GeneratorHarness.Run(
            [Samples.Errors],
            [
                (Samples.EnglishPath, Samples.English),
                (Samples.DutchPath, Samples.Dutch),
                (
                    "/src/Banking.Domain.Shared/locales/nl-BE.json",
                    """{ "audit.accounts.opened": "Rekening {accountName} geopend (BE)" }""")
            ]);

        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void MODL008_translation_placeholder_that_is_not_in_the_base_message()
    {
        var run = Samples.Run(dutch: Samples.Dutch.Replace("{accountName}", "{accountNaam}", StringComparison.Ordinal));

        var diagnostic = run.Single("MODL008");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(Samples.DutchPath, diagnostic.Location.GetLineSpan().Path);
        Assert.Contains("{accountNaam}", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void MODL009_duplicate_key_in_one_file()
    {
        var run = GeneratorHarness.Run(
            "namespace Banking;",
            (Samples.EnglishPath, "{\n  \"a.b\": \"one\",\n  \"a.b\": \"two\"\n}"));

        var diagnostic = run.Single("MODL009");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(2, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
    }

    [Fact]
    public void MODL009_duplicate_key_in_two_feature_files_of_one_language()
    {
        var run = GeneratorHarness.Run(
            ["namespace Banking;"],
            [
                ("/src/Banking/Accounts/locales/en.json", """{ "a.b": "one" }"""),
                ("/src/Banking/Customers/locales/en.json", """{ "a.b": "two" }""")
            ]);

        Assert.Contains(
            "Accounts",
            run.Single("MODL009").GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Feature_files_of_one_language_form_one_key_space()
    {
        var run = GeneratorHarness.Run(
            [Samples.Errors],
            [
                (
                    "/src/Banking/Accounts/locales/en.json",
                    """{ "accounts.max-reached": "{maximum, number} {actual, number}" }"""),
                (
                    "/src/Banking/Naming/locales/en.json",
                    """{ "accounts.name-invalid": "{reason, select, other {x}}" }"""),
            ]);

        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{ "a.b": 1 }""")]
    [InlineData("""{ "a.b": { "nested": "x" } }""")]
    [InlineData("""{ "a.b": "x" """)]
    [InlineData("not json")]
    [InlineData("""{ "a.b": "x" } trailing""")]
    [InlineData("""{ "a.b": "unterminated }""")]
    public void MODL010_file_that_is_not_a_flat_json_object_of_strings(string json)
    {
        var run = GeneratorHarness.Run("namespace Banking;", (Samples.EnglishPath, json));

        var diagnostic = run.Single("MODL010");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(Samples.EnglishPath, diagnostic.Location.GetLineSpan().Path);
    }

    [Fact]
    public void Metadata_comments_and_trailing_commas_are_allowed()
    {
        var run = GeneratorHarness.Run(
            "namespace Banking;",
            (Samples.EnglishPath, """
                {
                  // Accounts
                  "a.b": "x",
                  "@a.b": { "description": "d", "placeholders": { "n": { "type": "int", "example": [1, 2.5e3, true, null] } } },
                  /* trailing comma */
                }
                """));

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Contains("AB = \"a.b\"", run.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void MODL012_locale_files_without_a_base_language_file()
    {
        var run = GeneratorHarness.Run("namespace Banking;", (Samples.DutchPath, """{ "a.b": "x" }"""));

        var diagnostic = run.Single("MODL012");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("'en'", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void Base_language_comes_from_the_ModeratoBaseLanguage_build_property()
    {
        var run = GeneratorHarness.Run(
            [Samples.Errors],
            [
                (Samples.DutchPath, Samples.Dutch),
                (
                    "/src/Banking.Domain.Shared/locales/fr.json",
                    """{ "accounts.max-reached": "{maximum, number} {actual, number}" }""")
            ],
            baseLanguage: "nl");

        Assert.Equal(["MODL007", "MODL007"], run.Ids);
        Assert.Contains("public const string AuditAccountsOpened", run.Source, StringComparison.Ordinal);
    }
}
