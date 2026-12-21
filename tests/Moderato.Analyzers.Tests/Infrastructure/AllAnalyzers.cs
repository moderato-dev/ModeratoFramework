using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// Runs every analyzer and suppressor of Moderato.Analyzers on a compilation; collects analyzer exceptions.
/// </summary>
internal static class AllAnalyzers
{
    public static ImmutableArray<DiagnosticAnalyzer> Instances { get; } =
    [
        .. typeof(DiagnosticIds).Assembly.GetTypes()
            .Where(type => typeof(DiagnosticAnalyzer).IsAssignableFrom(type) && !type.IsAbstract)
            .Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type)!),
    ];

    public static async Task<(ImmutableArray<Diagnostic> Diagnostics, IReadOnlyCollection<Exception> Exceptions)>
        RunAsync(
        string assemblyName,
        params string[] sources)
    {
        var references = await Net11.ResolveAsync();
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [
                .. sources.Append(TestSetup.GlobalUsings).Select(
                    source => CSharpSyntaxTree.ParseText(source, Net11.ParseOptions))
            ],
            [.. references, await ResultsStandIn.ReferenceAsync()],
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var exceptions = new ConcurrentQueue<Exception>();
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]),
            (exception, _, _) => exceptions.Enqueue(exception),
            concurrentAnalysis: true,
            logAnalyzerExecutionTime: false);
        var diagnostics = await compilation.WithAnalyzers(Instances, options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        return (diagnostics, exceptions);
    }
}
