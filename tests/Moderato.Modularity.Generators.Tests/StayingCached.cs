using Microsoft.CodeAnalysis;

namespace Moderato.Modularity.Generators.Tests;

/// <summary>
/// The generator runs on every keystroke in a host project: an edit that changes no module list must stay cached.
/// </summary>
public sealed class StayingCached
{
    [Fact]
    public void An_edit_in_the_host_keeps_the_generated_file_cached()
    {
        var compilation = GeneratorHarness.CreateHost(GeneratorHarness.CallingHost);
        var driver = GeneratorHarness.CreateDriver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var edited = compilation.AddSyntaxTrees(
            GeneratorHarness.Parse("public static class Other { public static int Answer => 42; }", "Other.cs"));
        var result = driver.RunGenerators(
            edited,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        var outputs = result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(
            step => step.Outputs).ToList();
        Assert.NotEmpty(outputs);
        Assert.All(outputs, output => Assert.True(
            output.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
            $"{output.Value}: {output.Reason}"));
    }

    [Fact]
    public void An_edit_in_the_host_does_not_scan_the_referenced_assemblies_again()
    {
        var compilation = GeneratorHarness.CreateHost(GeneratorHarness.CallingHost);
        var driver = GeneratorHarness.CreateDriver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var edited = compilation.AddSyntaxTrees(
            GeneratorHarness.Parse("public static class Other { public static int Answer => 42; }", "Other.cs"));
        var result = driver.RunGenerators(
            edited,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        var scans = result.TrackedSteps[ReferencedModulesGenerator.ScanStep].SelectMany(step => step.Outputs).ToList();
        Assert.NotEmpty(scans);
        Assert.All(scans, output => Assert.True(
            output.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
            $"{output.Value}: {output.Reason}"));
    }

    [Fact]
    public void A_new_reference_scans_again_and_adds_its_module()
    {
        var compilation = GeneratorHarness.CreateHost(GeneratorHarness.CallingHost);
        var driver = GeneratorHarness.CreateDriver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var referenced = compilation.AddReferences(GeneratorHarness.CompileModule("Shop.Catalog.Module", """
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;
            using Moderato.Modularity;

            namespace Shop.Catalog.Module;

            public sealed class CatalogModule : IModule
            {
                public string Name => "catalog";
                public void Install(IServiceCollection services, IConfiguration configuration) { }
            }
            """));
        var result = driver.RunGenerators(
            referenced,
            TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        var scans = result.TrackedSteps[ReferencedModulesGenerator.ScanStep].SelectMany(step => step.Outputs).ToList();
        Assert.Contains(scans, output => output.Reason == IncrementalStepRunReason.Modified);
        Assert.Contains(
            result.GeneratedSources,
            source => source.SourceText.ToString().Contains(
                "global::Shop.Catalog.Module.CatalogModule",
                StringComparison.Ordinal));
    }
}
