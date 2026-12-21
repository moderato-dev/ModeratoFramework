using Microsoft.CodeAnalysis;

namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// The generator runs on every keystroke in every project downstream of a Domain project: it must stay cached.
/// </summary>
public sealed class StayingCached
{
    private const string Ids = """
        namespace Banking.Customers;

        [Moderato.StronglyTypedValues.StronglyTypedId]
        public readonly partial record struct CustomerId(long Value);
        """;

    [Fact]
    public void Unrelated_edit_keeps_every_step_and_output_cached()
    {
        var (driver, compilation) = RunOnce(Ids, "public static class Other { }");

        var edited = compilation.ReplaceSyntaxTree(
            compilation.SyntaxTrees.Last(),
            GeneratorHarness.Parse("public static class Other { public static int Answer => 42; }", "Source1.cs"));
        var result = driver.RunGenerators(
            edited,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        AssertAllCachedOrUnchanged(result);
    }

    [Fact]
    public void Whitespace_edit_in_an_id_file_keeps_the_outputs_unchanged()
    {
        var (driver, compilation) = RunOnce(Ids, "public static class Other { }");

        var edited = compilation.ReplaceSyntaxTree(
            compilation.SyntaxTrees.First(),
            GeneratorHarness.Parse(
                Ids.Replace(
                    "[Moderato.StronglyTypedValues.StronglyTypedId]",
                    "\n\n[Moderato.StronglyTypedValues.StronglyTypedId]",
                    StringComparison.Ordinal),
                "Source0.cs"));
        var result = driver.RunGenerators(
            edited,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        AssertAllCachedOrUnchanged(result);
    }

    [Fact]
    public void Adding_an_id_regenerates_the_catalog()
    {
        var (driver, compilation) = RunOnce(Ids, "public static class Other { }");

        var edited = compilation.AddSyntaxTrees(GeneratorHarness.Parse(
            "[Moderato.StronglyTypedValues.StronglyTypedId] public readonly partial record struct OrderId(int Value);",
            "Source2.cs"));
        var result = driver.RunGenerators(
            edited,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        var catalog = result.GeneratedSources.Single(
            source => source.HintName == "Banking.Domain.Shared.BankingStronglyTypedValues.g.cs");
        Assert.Contains("global::OrderId", catalog.SourceText.ToString(), StringComparison.Ordinal);
        Assert.Contains(
            result.TrackedSteps[StronglyTypedValueGenerator.TrackingNames.Catalog].SelectMany(step => step.Outputs),
            output => output.Reason == IncrementalStepRunReason.Modified);
    }

    private static (GeneratorDriver Driver, Compilation Compilation) RunOnce(params string[] sources)
    {
        var compilation = GeneratorHarness.CreateCompilation(sources);
        var driver = GeneratorHarness.CreateDriver().RunGenerators(compilation, TestContext.Current.CancellationToken);
        return (driver, compilation);
    }

    private static void AssertAllCachedOrUnchanged(GeneratorRunResult result)
    {
        Assert.Contains(StronglyTypedValueGenerator.TrackingNames.Ids, result.TrackedSteps.Keys);
        Assert.Contains(StronglyTypedValueGenerator.TrackingNames.Catalog, result.TrackedSteps.Keys);
        var outputs = result.TrackedSteps
            .Where(
                step =>
                    step.Key is StronglyTypedValueGenerator.TrackingNames.Ids
                        or StronglyTypedValueGenerator.TrackingNames.Catalog)
            .SelectMany(step => step.Value)
            .Concat(result.TrackedOutputSteps.SelectMany(step => step.Value))
            .SelectMany(step => step.Outputs);
        Assert.All(outputs, output => Assert.True(
            output.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
            $"{output.Value}: {output.Reason}"));
    }
}
