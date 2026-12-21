using Microsoft.CodeAnalysis;

namespace Moderato.Localization.Generators.Tests;

/// <summary>The generator runs on every keystroke in every project with locale files: it must stay cached.</summary>
public sealed class StayingCached
{
    private static readonly string[] TrackedSteps =
        [
            MessagesGenerator.TrackingNames.Errors,
            MessagesGenerator.TrackingNames.LocaleFiles,
            MessagesGenerator.TrackingNames.Messages
        ];

    [Fact]
    public void Unrelated_csharp_edit_keeps_every_step_and_output_cached()
    {
        var (driver, compilation, _) = RunOnce();

        var edited = compilation.ReplaceSyntaxTree(
            compilation.SyntaxTrees.Last(),
            GeneratorHarness.Parse("public static class Other { public static int Answer => 42; }", "Source1.cs"));
        var result = driver.RunGenerators(
            edited,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        AssertAllCachedOrUnchanged(result);
    }

    [Fact]
    public void Editing_the_base_file_regenerates_the_messages()
    {
        var (driver, compilation, texts) = RunOnce();

        var edited = driver.ReplaceAdditionalText(
            texts.English,
            GeneratorHarness.Text(
                Samples.EnglishPath,
                Samples.English.Replace(
                    "\"audit.accounts.opened\"",
                    "\"audit.accounts.closed\": \"Closed\", \"audit.accounts.opened\"",
                    StringComparison.Ordinal)));
        var result = edited.RunGenerators(
            compilation,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        Assert.Contains(
            "AuditAccountsClosed",
            result.GeneratedSources.Single().SourceText.ToString(),
            StringComparison.Ordinal);
        Assert.Contains(
            result.TrackedSteps[MessagesGenerator.TrackingNames.Messages].SelectMany(step => step.Outputs),
            output => output.Reason == IncrementalStepRunReason.Modified);
    }

    [Fact]
    public void Editing_a_translation_rechecks_without_touching_the_other_files()
    {
        var (driver, compilation, texts) = RunOnce();

        var edited = driver.ReplaceAdditionalText(
            texts.Dutch,
            GeneratorHarness.Text(
                Samples.DutchPath,
                Samples.Dutch.Replace("{accountName}", "{accountNaam}", StringComparison.Ordinal)));
        var result = edited.RunGenerators(
            compilation,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "MODL008");
        var files = result.TrackedSteps[
            MessagesGenerator.TrackingNames.LocaleFiles].SelectMany(step => step.Outputs).ToList();
        Assert.Contains(files, output => output.Reason == IncrementalStepRunReason.Modified);
        Assert.Contains(
            files,
            output => output.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged);
    }

    [Fact]
    public void Adding_an_error_regenerates_the_parameter_reader()
    {
        var (driver, compilation, _) = RunOnce();

        var edited = compilation.AddSyntaxTrees(GeneratorHarness.Parse(
            "public sealed record BlockedError() : Moderato.Results.DomainError(\"audit.accounts.opened\");",
            "Source2.cs"));
        var result = driver.RunGenerators(
            edited,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        Assert.Contains(
            "global::BlockedError",
            result.GeneratedSources.Single().SourceText.ToString(),
            StringComparison.Ordinal);
    }

    private static (
        GeneratorDriver Driver,
        Compilation Compilation,
        (AdditionalText English, AdditionalText Dutch) Texts) RunOnce()
    {
        var compilation = GeneratorHarness.CreateCompilation([Samples.Errors, "public static class Other { }"]);
        var texts = (
            English: GeneratorHarness.Text(Samples.EnglishPath, Samples.English),
            Dutch: GeneratorHarness.Text(Samples.DutchPath, Samples.Dutch));
        var driver = GeneratorHarness
            .CreateDriver([texts.English, texts.Dutch])
            .RunGenerators(compilation, TestContext.Current.CancellationToken);
        return (driver, compilation, texts);
    }

    private static void AssertAllCachedOrUnchanged(GeneratorRunResult result)
    {
        Assert.All(TrackedSteps, step => Assert.Contains(step, result.TrackedSteps.Keys));
        var outputs = result.TrackedSteps
            .Where(step => TrackedSteps.Contains(step.Key))
            .SelectMany(step => step.Value)
            .Concat(result.TrackedOutputSteps.SelectMany(step => step.Value))
            .SelectMany(step => step.Outputs);
        Assert.All(outputs, output => Assert.True(
            output.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
            $"{output.Value}: {output.Reason}"));
    }
}
