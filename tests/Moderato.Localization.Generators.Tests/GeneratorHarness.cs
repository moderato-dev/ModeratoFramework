using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Moderato.Results;

namespace Moderato.Localization.Generators.Tests;

/// <summary>
/// Runs <see cref="MessagesGenerator"/> on C# and locale files, the way the compiler does in a consumer project.
/// </summary>
internal static class GeneratorHarness
{
    public const string DefaultAssemblyName = "Banking.Domain.Shared";

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest, DocumentationMode.Diagnose);

    private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

    public static GeneratorRun Run(string source, params (string Path, string Json)[] files) =>
        Run([source], files);

    public static GeneratorRun Run(
        IReadOnlyList<string> sources,
        IReadOnlyList<(string Path, string Json)> files,
        string? baseLanguage = null,
        string assemblyName = DefaultAssemblyName)
    {
        var compilation = CreateCompilation(sources, assemblyName);
        var driver = CreateDriver(files.Select(file => Text(file.Path, file.Json)), baseLanguage)
            .RunGeneratorsAndUpdateCompilation(
                compilation,
                out var output,
                out _,
                TestContext.Current.CancellationToken);
        return new GeneratorRun(driver, output);
    }

    public static CSharpCompilation CreateCompilation(
        IReadOnlyList<string> sources,
        string assemblyName = DefaultAssemblyName,
        bool isReferencingResults = true) =>
        CSharpCompilation.Create(
            assemblyName,
            sources.Select((source, index) => Parse(source, $"Source{index}.cs")),
            isReferencingResults
                ? References
                : [
                    .. References.Where(
                        reference => !reference.Display!.EndsWith(
                            "Moderato.Results.dll",
                            StringComparison.OrdinalIgnoreCase))
                ],
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                warningLevel: 9999));

    public static GeneratorDriver CreateDriver(IEnumerable<AdditionalText> files, string? baseLanguage = null) =>
        CSharpGeneratorDriver.Create(
            [new MessagesGenerator().AsSourceGenerator()],
            additionalTexts: [.. files],
            parseOptions: ParseOptions,
            optionsProvider: new OptionsProvider(baseLanguage),
            driverOptions: new GeneratorDriverOptions(
                IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

    public static SyntaxTree Parse(string source, string path) =>
        CSharpSyntaxTree.ParseText(
            source,
            ParseOptions,
            path,
            cancellationToken: TestContext.Current.CancellationToken);

    public static AdditionalText Text(string path, string content) => new InMemoryText(path, content);

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        // The running runtime's own assemblies (net11.0) plus Moderato.Results (DomainError).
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
            MetadataReference.CreateFromFile(typeof(DomainError).Assembly.Location),
        ];
    }

    private sealed class InMemoryText(
        string path,
        string content
    ) : AdditionalText
    {
        private readonly SourceText _text = SourceText.From(content);

        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
    }

    /// <summary>What the package props make visible: <c>build_property.ModeratoBaseLanguage</c>.</summary>
    private sealed class OptionsProvider(
        string? baseLanguage
    ) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(baseLanguage);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Options.Empty;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => Options.Empty;

        private sealed class Options(
            string? baseLanguage
        ) : AnalyzerConfigOptions
        {
            public static readonly Options Empty = new(null);

            public override bool TryGetValue(string key, out string value)
            {
                value = baseLanguage ?? string.Empty;
                return key == "build_property.ModeratoBaseLanguage" && baseLanguage is not null;
            }
        }
    }
}

/// <summary>
/// Result of one generator run: generated sources, generator diagnostics and the compilation including the output.
/// </summary>
internal sealed record GeneratorRun(GeneratorDriver Driver, Compilation Compilation)
{
    public GeneratorRunResult Result => Driver.GetRunResult().Results.Single();

    public ImmutableArray<Diagnostic> GeneratorDiagnostics => Result.Diagnostics;

    public IReadOnlyList<string> Ids =>
        [.. GeneratorDiagnostics.Select(diagnostic => diagnostic.Id).Order(StringComparer.Ordinal)];

    public IReadOnlyList<string> HintNames => [.. Result.GeneratedSources.Select(source => source.HintName)];

    public string Source => Result.GeneratedSources.Single().SourceText.ToString();

    /// <summary>
    /// Compiler errors and warnings of the consumer compilation (the repo suppresses CS1591 on purpose).
    /// </summary>
    public IReadOnlyList<Diagnostic> CompilationProblems =>
    [
        .. Compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning && diagnostic.Id != "CS1591"),
    ];

    public Diagnostic Single(string id) => Assert.Single(GeneratorDiagnostics, diagnostic => diagnostic.Id == id);
}
