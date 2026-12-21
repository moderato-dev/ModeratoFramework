using System.Collections.Immutable;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// Runs <typeparamref name="TAnalyzer"/> on markup source (<c>{|MOD0101:…|}</c>) and compares diagnostics.
/// </summary>
internal sealed class AnalyzerSpec<TAnalyzer> : CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
    where TAnalyzer : DiagnosticAnalyzer, new()
{
    private ImmutableArray<DiagnosticAnalyzer> _extraAnalyzers = [];

    public static Task VerifyAsync(string source, params DiagnosticResult[] expected) =>
        VerifyAsync(source, TestSetup.DefaultAssemblyName, expected);

    public static async Task VerifyAsync(string source, string assemblyName, params DiagnosticResult[] expected)
    {
        var spec = await CreateAsync(source, assemblyName);
        spec.ExpectedDiagnostics.AddRange(expected);
        await spec.RunAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<AnalyzerSpec<TAnalyzer>> CreateAsync(
        string source,
        string assemblyName = TestSetup.DefaultAssemblyName)
    {
        var spec = new AnalyzerSpec<TAnalyzer> { TestCode = source };
        await TestSetup.ApplyAsync(spec, assemblyName);
        return spec;
    }

    /// <summary>
    /// Runs with another analyzer next to <typeparamref name="TAnalyzer"/> (e.g. one a suppressor acts on).
    /// </summary>
    public Task RunWithAsync(DiagnosticAnalyzer analyzer, CancellationToken cancellationToken)
    {
        _extraAnalyzers = [analyzer];
        return RunAsync(cancellationToken);
    }

    protected override IEnumerable<DiagnosticAnalyzer> GetDiagnosticAnalyzers() =>
        [.. base.GetDiagnosticAnalyzers(), .. _extraAnalyzers];
}
