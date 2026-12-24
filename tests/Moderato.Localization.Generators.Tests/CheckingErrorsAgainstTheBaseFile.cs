using Microsoft.CodeAnalysis;

namespace Moderato.Localization.Generators.Tests;

/// <summary>
/// Every <c>DomainError</c> needs a key in the base-language file whose placeholders are the error's parameters.
/// </summary>
public sealed class CheckingErrorsAgainstTheBaseFile
{
    [Theory]
    [InlineData("public sealed record DynamicError(string Area) : DomainError(Area + \".dynamic\");")]
    [InlineData(
        "public sealed record FieldError() : DomainError(Codes.Field); public static class Codes { public static "
        + "readonly string Field = \"a.b\"; }")]
    public void MODL001_code_that_is_not_a_compile_time_constant(string declaration)
    {
        var run = GeneratorHarness.Run(
            $"using Moderato.Results;\n{declaration}",
            (Samples.EnglishPath, """{ "a.b": "x" }"""));

        var diagnostic = run.Single("MODL001");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("Source0.cs", diagnostic.Location.GetLineSpan().Path);
    }

    [Fact]
    public void Code_from_a_constant_is_fine()
    {
        var run = GeneratorHarness.Run(
            """
            using Moderato.Results;
            public static class Codes { public const string Blocked = "accounts.customer-blocked"; }
            public sealed record CustomerBlockedError() : DomainError(Codes.Blocked);
            """,
            (Samples.EnglishPath, """{ "accounts.customer-blocked": "Blocked." }"""));

        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void MODL002_also_for_an_error_that_takes_its_code_through_an_error_kind()
    {
        var run = GeneratorHarness.Run(
            """
            using Moderato.Results;
            public sealed record AccountClosedError(long AccountId) : StateConflictError("accounts.closed");
            """,
            (Samples.EnglishPath, """{ "accounts.other": "Other." }"""));

        Assert.Contains(
            "'accounts.closed'",
            run.Single("MODL002").GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }

    [Fact]
    public void MODL002_error_code_without_a_key_in_the_base_file()
    {
        var run = Samples.Run(
            english: """{ "accounts.max-reached": "At most {maximum, number}; you have {actual, number}." }""",
            dutch: "{}");

        var diagnostic = run.Single("MODL002");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains(
            "'accounts.name-invalid'",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
        Assert.Contains(
            "InvalidAccountNameError",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
        var tree = Assert.Single(
            run.Compilation.SyntaxTrees,
            tree => tree.FilePath == diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(
            "\"accounts.name-invalid\"",
            tree.GetText(TestContext.Current.CancellationToken).ToString(diagnostic.Location.SourceSpan));
    }

    [Fact]
    public void MODL002_for_every_error_when_the_project_has_no_locale_files()
    {
        var run = GeneratorHarness.Run(Samples.Errors);

        Assert.Equal(["MODL002", "MODL002"], run.Ids);
    }

    [Fact]
    public void MODL003_message_placeholder_the_error_does_not_have()
    {
        var run = Samples.Run(
            english: Samples.English.Replace("{actual, number}", "{current, number}", StringComparison.Ordinal));

        var diagnostic = Assert.Single(run.GeneratorDiagnostics, diagnostic => diagnostic.Id == "MODL003");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(Samples.EnglishPath, diagnostic.Location.GetLineSpan().Path);
        Assert.Contains("{current}", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains(
            "actual, maximum",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }

    [Fact]
    public void MODL004_error_parameter_not_used_in_the_message_is_only_information()
    {
        var run = Samples.Run(
            english: Samples.English.Replace("; you have {actual, number}", string.Empty, StringComparison.Ordinal),
            dutch: Samples.Dutch.Replace("; u hebt er {actual, number}", string.Empty, StringComparison.Ordinal));

        var diagnostic = run.Single("MODL004");
        Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
        Assert.Contains("Actual", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal("Source0.cs", diagnostic.Location.GetLineSpan().Path);
    }

    [Fact]
    public void Placeholders_inside_plural_and_select_count_as_used()
    {
        var run = Samples.Run(
            english: Samples.English.Replace(
                "At most {maximum, number} accounts; you have {actual, number}.",
                "{maximum, plural, one {At most # account} other {At most # accounts}}{actual, select, other {.}}",
                StringComparison.Ordinal));

        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void MODL011_two_errors_with_the_same_code()
    {
        var run = Samples.Run(
            errors: Samples.Errors + "\npublic sealed record OtherError(int Actual, int Maximum) : "
                + "DomainError(\"accounts.max-reached\");");

        var diagnostic = run.Single("MODL011");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains(
            "MaxAccountsReachedError",
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
    }
}
