using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// Runs <see cref="StronglyTypedValueGenerator"/> on source text, the way the compiler does in a consumer project.
/// </summary>
internal static class GeneratorHarness
{
    public const string DefaultAssemblyName = "Banking.Domain.Shared";

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest, DocumentationMode.Diagnose);

    private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

    public static GeneratorRun Run(string source, string assemblyName = DefaultAssemblyName) =>
        Run([source], assemblyName);

    public static GeneratorRun Run(IReadOnlyList<string> sources, string assemblyName = DefaultAssemblyName)
    {
        var compilation = CreateCompilation(sources, assemblyName);
        var driver = CreateDriver().RunGeneratorsAndUpdateCompilation(
            compilation,
            out var output,
            out _,
            TestContext.Current.CancellationToken);
        return new GeneratorRun(driver, output);
    }

    public static CSharpCompilation CreateCompilation(
        IReadOnlyList<string> sources,
        string assemblyName = DefaultAssemblyName) =>
        CSharpCompilation.Create(
            assemblyName,
            sources.Select(
                (source, index) => CSharpSyntaxTree.ParseText(
                    source,
                    ParseOptions,
                    path: $"Source{index}.cs",
                    cancellationToken: TestContext.Current.CancellationToken)),
            References,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                warningLevel: 9999));

    public static GeneratorDriver CreateDriver() =>
        CSharpGeneratorDriver.Create(
            [new StronglyTypedValueGenerator().AsSourceGenerator()],
            parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(
                IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

    public static SyntaxTree Parse(string source, string path) =>
        CSharpSyntaxTree.ParseText(
            source,
            ParseOptions,
            path,
            cancellationToken: TestContext.Current.CancellationToken);

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        // The running runtime's own assemblies (net11.0) plus the Moderato.StronglyTypedValues and Moderato.Results
        // contracts the generated code uses.
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return
        [
            .. trustedAssemblies
                .Where(
                    path => string.Equals(
                        Path.GetDirectoryName(path),
                        runtimeDirectory,
                        StringComparison.OrdinalIgnoreCase))
                .Select(path => MetadataReference.CreateFromFile(path)),
            MetadataReference.CreateFromFile(typeof(IStronglyTypedValueCatalog).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Moderato.Results.DomainError).Assembly.Location),
        ];
    }
}

/// <summary>
/// Result of one generator run: generated sources, generator diagnostics and the compilation including the output.
/// </summary>
internal sealed record GeneratorRun(GeneratorDriver Driver, Compilation Compilation)
{
    public GeneratorRunResult Result => Driver.GetRunResult().Results.Single();

    public ImmutableArray<Diagnostic> GeneratorDiagnostics => Result.Diagnostics;

    public IReadOnlyList<string> HintNames => [.. Result.GeneratedSources.Select(source => source.HintName)];

    public string Source(string hintName) =>
        Result.GeneratedSources.Single(source => source.HintName == hintName).SourceText.ToString();

    /// <summary>
    /// Compiler errors and warnings of the consumer compilation (the repo suppresses CS1591 on purpose).
    /// </summary>
    public IReadOnlyList<Diagnostic> CompilationProblems =>
    [
        .. Compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning && diagnostic.Id != "CS1591"),
    ];
}
