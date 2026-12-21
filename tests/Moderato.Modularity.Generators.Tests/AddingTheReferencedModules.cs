namespace Moderato.Modularity.Generators.Tests;

/// <summary>
/// <c>builder.AddReferencedModules()</c>: one explicit <c>AddModule&lt;T&gt;()</c> per module the host project
/// references, found at compile time (ADR-0019, ADR-0044); nothing for a host that does not call it.
/// </summary>
public sealed class AddingTheReferencedModules
{
    private const string Catalog = """
        using Microsoft.Extensions.Configuration;
        using Microsoft.Extensions.DependencyInjection;
        using Moderato.Modularity;

        namespace Shop.Catalog.Module;

        public sealed class CatalogModule : IModule
        {
            public string Name => "catalog";
            public void Install(IServiceCollection services, IConfiguration configuration) { }
        }
        """;

    private const string Orders = """
        using Microsoft.Extensions.Configuration;
        using Microsoft.Extensions.DependencyInjection;
        using Moderato.Modularity;

        namespace Shop.Orders.Module;

        public sealed class OrdersModule : IModule
        {
            public string Name => "orders";
            public void Install(IServiceCollection services, IConfiguration configuration) { }
        }
        """;

    [Fact]
    public void The_static_call_form_adds_the_modules_too()
    {
        const string host = """
            using Microsoft.Extensions.Hosting;
            using static Moderato.Modularity.ReferencedModulesHostApplicationBuilderExtensions;

            namespace Shop.Host;

            internal static class AppModules
            {
                public static void Add(IHostApplicationBuilder builder) => AddReferencedModules(builder);
            }
            """;

        var run = GeneratorHarness.Run(host, ("Shop.Catalog.Module", Catalog));

        Assert.Equal(["builder.AddModule<global::Shop.Catalog.Module.CatalogModule>();"], run.AddModuleLines);
    }

    [Fact]
    public void The_generated_code_names_the_generator_assembly_version()
    {
        var run = GeneratorHarness.Run(GeneratorHarness.CallingHost, ("Shop.Catalog.Module", Catalog));

        var version = typeof(ReferencedModulesGenerator).Assembly.GetName().Version!.ToString();
        Assert.Contains(
            $"GeneratedCode(\"Moderato.Modularity.Generators\", \"{version}\")",
            run.Source(ReferencedModulesGenerator.HintName),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_host_that_calls_it_adds_every_referenced_module_in_name_order()
    {
        var run = GeneratorHarness.Run(
            GeneratorHarness.CallingHost,
            ("Shop.Orders.Module", Orders),
            ("Shop.Catalog.Module", Catalog));

        Assert.Equal(
            [
                "builder.AddModule<global::Shop.Catalog.Module.CatalogModule>();",
                "builder.AddModule<global::Shop.Orders.Module.OrdersModule>();"
            ],
            run.AddModuleLines);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void The_generated_file_is_AppModules_g_cs()
    {
        var run = GeneratorHarness.Run(GeneratorHarness.CallingHost, ("Shop.Catalog.Module", Catalog));

        Assert.Equal(["AppModules.g.cs"], run.HintNames);
    }

    [Fact]
    public void A_host_that_does_not_call_it_gets_nothing()
    {
        const string host = """
            using Microsoft.Extensions.Hosting;
            using Moderato.Modularity;

            namespace Shop.Host;

            internal static class AppModules
            {
                public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder) =>
                    builder.AddModule<Shop.Catalog.Module.CatalogModule>();
            }
            """;

        var run = GeneratorHarness.Run(host, ("Shop.Catalog.Module", Catalog));

        Assert.Empty(run.HintNames);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void A_host_without_modules_compiles_with_an_empty_body()
    {
        var run = GeneratorHarness.Run(GeneratorHarness.CallingHost);

        Assert.Empty(run.AddModuleLines);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Framework_modules_abstract_generic_internal_and_constructor_bound_modules_are_left_out()
    {
        const string others = """
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;
            using Moderato.Modularity;

            namespace Shop.Others;

            public abstract class BaseModule : IModule
            {
                public abstract string Name { get; }
                public void Install(IServiceCollection services, IConfiguration configuration) { }
            }

            public sealed class AuditModule : BaseModule, IFrameworkModule { public override string Name => "audit"; }

            public sealed class GenericModule<T> : BaseModule { public override string Name => "generic"; }

            internal sealed class HiddenModule : BaseModule { public override string Name => "hidden"; }

            public sealed class ConfiguredModule(string name) : BaseModule { public override string Name => name; }

            public static class Outer
            {
                public sealed class NestedModule : BaseModule { public override string Name => "nested"; }
            }

            public sealed class DerivedModule : BaseModule { public override string Name => "derived"; }
            """;

        var run = GeneratorHarness.Run(GeneratorHarness.CallingHost, ("Shop.Others", others));

        Assert.Equal(
            [
                "builder.AddModule<global::Shop.Others.DerivedModule>();",
                "builder.AddModule<global::Shop.Others.Outer.NestedModule>();"
            ],
            run.AddModuleLines);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Modules_declared_in_the_host_itself_are_left_out()
    {
        const string host = """
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.Hosting;
            using Moderato.Modularity;

            namespace Shop.Host
            {
                public sealed class LocalModule : IModule
                {
                    public string Name => "local";
                    public void Install(IServiceCollection services, IConfiguration configuration) { }
                }

                internal static class AppModules
                {
                    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder) => builder.AddReferencedModules();
                }
            }
            """;

        var run = GeneratorHarness.Run(host);

        Assert.Empty(run.AddModuleLines);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void The_generated_body_is_what_an_eject_copies_into_AppModules_cs()
    {
        var run = GeneratorHarness.Run(GeneratorHarness.CallingHost, ("Shop.Catalog.Module", Catalog));

        var source = run.Source("AppModules.g.cs");
        Assert.Contains("// <auto-generated/>", source, StringComparison.Ordinal);
        Assert.Contains("Eject", source, StringComparison.Ordinal);
        Assert.Contains(
            "public static global::Microsoft.Extensions.Hosting.IHostApplicationBuilder AddReferencedModules(this "
            + "global::Microsoft.Extensions.Hosting.IHostApplicationBuilder builder)",
            source,
            StringComparison.Ordinal);
    }
}
