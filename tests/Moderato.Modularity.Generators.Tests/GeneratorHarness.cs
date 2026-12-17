using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Modularity.Generators.Tests;

/// <summary>
/// Runs <see cref="ReferencedModulesGenerator"/> on a host project, the way the compiler does: the host's source plus module
/// assemblies it references (compiled in memory from source).
/// </summary>
internal static class GeneratorHarness
{
    public const string HostAssemblyName = "Shop.Host";

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest, DocumentationMode.Diagnose);

    private static readonly ImmutableArray<MetadataReference> FrameworkReferences = LoadReferences();

    /// <summary>The usual host: a static <c>AppModules</c> that calls <c>AddReferencedModules()</c>.</summary>
    public const string CallingHost = """
        using Microsoft.Extensions.Hosting;
        using Moderato.Modularity;

        namespace Shop.Host;

        internal static class AppModules
        {
            public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
            {
                builder.AddReferencedModules();
                return builder;
            }
        }
        """;

    public static GeneratorRun Run(string hostSource, params (string AssemblyName, string Source)[] modules)
    {
        var compilation = CreateHost(hostSource, modules);
        var driver = CreateDriver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);
        return new GeneratorRun(driver, output);
    }

    public static CSharpCompilation CreateHost(string hostSource, params (string AssemblyName, string Source)[] modules) =>
        CSharpCompilation.Create(
            HostAssemblyName,
            [Parse(hostSource, "AppModules.cs")],
            [.. FrameworkReferences, .. modules.Select(module => CompileModule(module.AssemblyName, module.Source))],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, warningLevel: 9999));

    public static GeneratorDriver CreateDriver() =>
        CSharpGeneratorDriver.Create(
            [new ReferencedModulesGenerator().AsSourceGenerator()],
            parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    public static SyntaxTree Parse(string source, string path) =>
        CSharpSyntaxTree.ParseText(source, ParseOptions, path, cancellationToken: TestContext.Current.CancellationToken);

    private static PortableExecutableReference CompileModule(string assemblyName, string source)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [Parse(source, $"{assemblyName}.cs")],
            FrameworkReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        return MetadataReference.CreateFromImage(image.ToArray());
    }

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        // The running runtime's own assemblies (net11.0) plus IModule, AddModule and the abstractions they use.
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return
        [
            .. trustedAssemblies
                .Where(path => string.Equals(Path.GetDirectoryName(path), runtimeDirectory, StringComparison.OrdinalIgnoreCase))
                .Select(path => MetadataReference.CreateFromFile(path)),
            MetadataReference.CreateFromFile(typeof(IModule).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IHostApplicationBuilder).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IConfiguration).Assembly.Location),
        ];
    }
}

/// <summary>Result of one generator run: generated sources and the host compilation including the output.</summary>
internal sealed record GeneratorRun(GeneratorDriver Driver, Compilation Compilation)
{
    public GeneratorRunResult Result => Driver.GetRunResult().Results.Single();

    public IReadOnlyList<string> HintNames => [.. Result.GeneratedSources.Select(source => source.HintName)];

    public string Source(string hintName) =>
        Result.GeneratedSources.Single(source => source.HintName == hintName).SourceText.ToString();

    /// <summary>Compiler errors and warnings of the host compilation.</summary>
    public IReadOnlyList<Diagnostic> CompilationProblems =>
    [
        .. Compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning && diagnostic.Id != "CS1591"),
    ];

    /// <summary>The <c>AddModule&lt;T&gt;()</c> lines of the generated file, in order.</summary>
    public IReadOnlyList<string> AddModuleLines =>
    [
        .. Source(ReferencedModulesGenerator.HintName).Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("builder.AddModule<", StringComparison.Ordinal)),
    ];
}
