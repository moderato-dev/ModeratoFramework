using Microsoft.CodeAnalysis;
using Moderato.Analyzers.Results;

namespace Moderato.Analyzers;

/// <summary>What kind of project a compilation is, from its assembly name and references.</summary>
internal static class CompilationKinds
{
    private static readonly string[] TestFrameworks =
    [
        "xunit.core",
        "xunit.v3.core",
        "nunit.framework",
        "Microsoft.VisualStudio.TestPlatform.TestFramework",
        "TUnit.Core",
    ];

    /// <summary>Assembly name ends with <c>Tests</c>, or it references a test framework.</summary>
    public static bool IsTestProject(Compilation compilation)
    {
        if (compilation.AssemblyName?.EndsWith("Tests", StringComparison.Ordinal) == true)
            return true;

        foreach (var reference in compilation.ReferencedAssemblyNames)
        {
            if (Array.IndexOf(TestFrameworks, reference.Name) >= 0)
                return true;
        }

        return false;
    }

    /// <summary>Moderato.Results itself: it implements the primitives the result rules protect.</summary>
    public static bool IsResultsPackage(Compilation compilation) =>
        string.Equals(compilation.AssemblyName, ResultTypeNames.Assembly, StringComparison.Ordinal);
}
