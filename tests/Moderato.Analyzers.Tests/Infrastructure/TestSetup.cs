using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// Shared setup of analyzer and code fix tests: net11.0 / C# 15, nullable on, implicit usings, the Moderato.Results
/// stand-in, and an assembly name (default <c>Banking.Application</c>: a module project that is not a test project).
/// </summary>
internal static class TestSetup
{
    public const string DefaultAssemblyName = "Banking.Application";

    public const string GlobalUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.Linq;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using Moderato.Results;
        """;

    public static DiagnosticResult Diagnostic(string id) => new(id, DiagnosticSeverity.Warning);

    public static async Task ApplyAsync<TVerifier>(AnalyzerTest<TVerifier> test, string assemblyName)
        where TVerifier : IVerifier, new()
    {
        test.ReferenceAssemblies = Net11.ReferenceAssemblies;
        test.TestState.Sources.Add(("GlobalUsings.cs", GlobalUsings));
        test.TestState.AdditionalReferences.Add(await ResultsStandIn.ReferenceAsync());
        test.SolutionTransforms.Add((solution, projectId) =>
        {
            var project = solution.GetProject(projectId)!;
            return solution
                .WithProjectAssemblyName(projectId, assemblyName)
                .WithProjectParseOptions(
                    projectId,
                    ((CSharpParseOptions)project.ParseOptions!).WithLanguageVersion(Net11.Language))
                .WithProjectCompilationOptions(
                    projectId,
                    ((CSharpCompilationOptions)project.CompilationOptions!).WithNullableContextOptions(
                        NullableContextOptions.Enable));
        });
    }
}
