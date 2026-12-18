using Microsoft.CodeAnalysis;

namespace Moderato.Modularity.Generators.Tests;

/// <summary>
/// <c>ReferencedModuleMigrations.MigrateReferencedModules(...)</c> in the Migrator: one <c>&lt;M&gt;Migrations.MigrateUp</c> per
/// referenced migrations assembly marked <c>[assembly: ModuleMigrationsAssembly(...)]</c>, found at compile time (ADR-0005,
/// ADR-0044), cancellation checked before each module; nothing for a project that does not call it.
/// </summary>
public sealed class MigratingTheReferencedModules
{
    private const string Catalog = """
        using Microsoft.Extensions.Logging;
        using Moderato.Migrations;

        [assembly: ModuleMigrationsAssembly(typeof(Shop.Catalog.Database.Migrations.CatalogMigrations), "Catalog")]

        namespace Shop.Catalog.Database.Migrations;

        public static class CatalogMigrations
        {
            public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) { }
        }
        """;

    private const string Orders = """
        using Microsoft.Extensions.Logging;
        using Moderato.Migrations;

        [assembly: ModuleMigrationsAssembly(typeof(Shop.Orders.Database.Migrations.OrdersMigrations), "Orders")]

        namespace Shop.Orders.Database.Migrations;

        public static class OrdersMigrations
        {
            public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) { }
        }
        """;

    [Fact]
    public void A_migrator_that_calls_it_migrates_every_marked_assembly_in_name_order_checking_cancellation_before_each()
    {
        var run = GeneratorHarness.RunMigrator(GeneratorHarness.CallingMigrator, ("Shop.Orders.Database.Migrations", Orders), ("Shop.Catalog.Database.Migrations", Catalog));

        Assert.Equal(
            [
                "cancellationToken.ThrowIfCancellationRequested();",
                "global::Shop.Catalog.Database.Migrations.CatalogMigrations.MigrateUp(connectionString(\"Catalog\"), loggerFactory);",
                "cancellationToken.ThrowIfCancellationRequested();",
                "global::Shop.Orders.Database.Migrations.OrdersMigrations.MigrateUp(connectionString(\"Orders\"), loggerFactory);",
            ],
            run.MigrateLines);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void A_marker_naming_a_migrations_type_of_another_assembly_is_ignored()
    {
        const string foreign = """
            using Moderato.Migrations;

            [assembly: ModuleMigrationsAssembly(typeof(Moderato.Migrations.ModuleMigrations), "Foreign")]

            namespace Shop.Foreign;

            public static class Placeholder;
            """;

        var run = GeneratorHarness.RunMigrator(GeneratorHarness.CallingMigrator, ("Shop.Catalog.Database.Migrations", Catalog), ("Shop.Foreign", foreign));

        Assert.Equal(
            [
                "cancellationToken.ThrowIfCancellationRequested();",
                "global::Shop.Catalog.Database.Migrations.CatalogMigrations.MigrateUp(connectionString(\"Catalog\"), loggerFactory);",
            ],
            run.MigrateLines);
    }

    [Fact]
    public void The_generated_file_is_ReferencedModuleMigrations_g_cs()
    {
        var run = GeneratorHarness.RunMigrator(GeneratorHarness.CallingMigrator, ("Shop.Catalog.Database.Migrations", Catalog));

        Assert.Equal(["ReferencedModuleMigrations.g.cs"], run.HintNames);
    }

    [Fact]
    public void A_project_that_does_not_call_it_gets_nothing()
    {
        const string migrator = """
            namespace Shop.Migrator;

            public static class DatabaseMigrations
            {
                public static void Run(string connectionString) => Shop.Catalog.Database.Migrations.CatalogMigrations.MigrateUp(connectionString);
            }
            """;

        var run = GeneratorHarness.RunMigrator(migrator, ("Shop.Catalog.Database.Migrations", Catalog));

        Assert.Empty(run.HintNames);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void A_migrations_assembly_without_the_marker_is_left_out()
    {
        const string unmarked = """
            using Microsoft.Extensions.Logging;

            namespace Shop.Legacy.Database.Migrations;

            public static class LegacyMigrations
            {
                public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) { }
            }
            """;

        var run = GeneratorHarness.RunMigrator(GeneratorHarness.CallingMigrator, ("Shop.Legacy.Database.Migrations", unmarked), ("Shop.Catalog.Database.Migrations", Catalog));

        Assert.Equal(
            [
                "cancellationToken.ThrowIfCancellationRequested();",
                "global::Shop.Catalog.Database.Migrations.CatalogMigrations.MigrateUp(connectionString(\"Catalog\"), loggerFactory);",
            ],
            run.MigrateLines);
    }

    [Fact]
    public void A_migrator_without_module_migrations_compiles_with_an_empty_body()
    {
        var run = GeneratorHarness.RunMigrator(GeneratorHarness.CallingMigrator);

        Assert.Empty(run.MigrateLines);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void The_connection_string_name_is_written_as_an_escaped_literal()
    {
        const string quoted = """
            using Microsoft.Extensions.Logging;
            using Moderato.Migrations;

            [assembly: ModuleMigrationsAssembly(typeof(Shop.Odd.OddMigrations), "Odd\"Name")]

            namespace Shop.Odd;

            public static class OddMigrations
            {
                public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) { }
            }
            """;

        var run = GeneratorHarness.RunMigrator(GeneratorHarness.CallingMigrator, ("Shop.Odd", quoted));

        Assert.Contains("global::Shop.Odd.OddMigrations.MigrateUp(connectionString(\"Odd\\\"Name\"), loggerFactory);", run.MigrateLines);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void The_generated_file_is_marked_generated_and_says_how_to_eject()
    {
        var run = GeneratorHarness.RunMigrator(GeneratorHarness.CallingMigrator, ("Shop.Catalog.Database.Migrations", Catalog));

        var source = run.Source(ReferencedModuleMigrationsGenerator.HintName);
        Assert.Contains("// <auto-generated/>", source, StringComparison.Ordinal);
        Assert.Contains("Eject", source, StringComparison.Ordinal);
        var version = typeof(ReferencedModuleMigrationsGenerator).Assembly.GetName().Version!.ToString();
        Assert.Contains($"GeneratedCode(\"Moderato.Modularity.Generators\", \"{version}\")", source, StringComparison.Ordinal);
    }

    [Fact]
    public void An_edit_in_the_migrator_does_not_scan_the_referenced_assemblies_again()
    {
        var compilation = GeneratorHarness.CreateHost(GeneratorHarness.CallingMigrator, ("Shop.Catalog.Database.Migrations", Catalog));
        var driver = GeneratorHarness.CreateDriver(new ReferencedModuleMigrationsGenerator()).RunGenerators(compilation, TestContext.Current.CancellationToken);

        var edited = compilation.AddSyntaxTrees(GeneratorHarness.Parse("public static class Other { public static int Answer => 42; }", "Other.cs"));
        var result = driver.RunGenerators(edited, TestContext.Current.CancellationToken).GetRunResult().Results.Single();

        var steps = result.TrackedSteps[ReferencedModuleMigrationsGenerator.ScanStep].SelectMany(step => step.Outputs)
            .Concat(result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(step => step.Outputs)).ToList();
        Assert.NotEmpty(steps);
        Assert.All(steps, output => Assert.True(
            output.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
            $"{output.Value}: {output.Reason}"));
    }
}
