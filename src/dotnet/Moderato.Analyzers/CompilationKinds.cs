using Microsoft.CodeAnalysis;
using Moderato.Analyzers.Results;

namespace Moderato.Analyzers;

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

    // Moderato.Results implements the primitives the result rules protect.
    public static bool IsResultsPackage(Compilation compilation) =>
        string.Equals(compilation.AssemblyName, ResultTypeNames.Assembly, StringComparison.Ordinal);
}
