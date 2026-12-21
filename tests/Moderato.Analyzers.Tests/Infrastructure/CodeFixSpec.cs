using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// Runs <typeparamref name="TAnalyzer"/> and <typeparamref name="TFix"/>; <c>fixedSource</c> = source when no fix
/// applies.
/// </summary>
internal sealed class CodeFixSpec<TAnalyzer, TFix> : CSharpCodeFixTest<TAnalyzer, TFix, DefaultVerifier>
    where TAnalyzer : DiagnosticAnalyzer, new()
    where TFix : CodeFixProvider, new()
{
    public static async Task VerifyAsync(string source, string fixedSource)
    {
        var spec = new CodeFixSpec<TAnalyzer, TFix> { TestCode = source, FixedCode = fixedSource };
        await TestSetup.ApplyAsync(spec, TestSetup.DefaultAssemblyName);
        spec.FixedState.Sources.Add(("GlobalUsings.cs", TestSetup.GlobalUsings));
        await spec.RunAsync(TestContext.Current.CancellationToken);
    }
}
