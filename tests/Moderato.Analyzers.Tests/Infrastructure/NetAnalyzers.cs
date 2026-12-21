using System.Reflection;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// The real rules of the SDK's .NET analyzers (copied to the output by the project file), for tests that pin how a CA
/// rule meets union code. <see cref="NetAnalyzersStandIn"/> covers rules whose trigger is trivial to imitate.
/// </summary>
internal static class NetAnalyzers
{
    private static readonly Lazy<Assembly[]> Assemblies = new(() =>
        [.. new[] { "Microsoft.CodeAnalysis.NetAnalyzers.dll", "Microsoft.CodeAnalysis.CSharp.NetAnalyzers.dll" }
            .Select(file => Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "NetAnalyzers", file)))]);

    /// <summary>The C# analyzer that reports <paramref name="id"/>.</summary>
    public static DiagnosticAnalyzer For(string id) =>
        Assemblies.Value
            .SelectMany(assembly => assembly.GetTypes())
            .Where(
                type => typeof(DiagnosticAnalyzer).IsAssignableFrom(
                    type) && !type.IsAbstract && !type.ContainsGenericParameters)
            .Where(type => type.GetCustomAttribute<DiagnosticAnalyzerAttribute>()?.Languages.Contains("C#") == true)
            .Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type, nonPublic: true)!)
            .First(analyzer => analyzer.SupportedDiagnostics.Any(descriptor => descriptor.Id == id));
}
