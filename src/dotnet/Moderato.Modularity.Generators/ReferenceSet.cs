using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Moderato.Modularity.Generators;

/// <summary>
/// The pipeline key of a scan of the referenced assemblies: compares the references by identity
/// (<see cref="Comparer"/>), so an edit in the project's own source leaves the scan cached. Keeps the compilation only
/// until the scan has run: a pipeline value must not keep a Compilation alive. References are immutable, so the same
/// instances mean the same content.
/// </summary>
internal sealed class ReferenceSet(
    Compilation compilation
)
{
    private Compilation? compilation = compilation;

    public ImmutableArray<MetadataReference> References { get; } = [.. compilation.References];

    public EquatableArray<T> Scan<T>(
        Func<Compilation, CancellationToken, EquatableArray<T>> scan,
        CancellationToken cancellationToken)
        where T : IEquatable<T>
    {
        var found = scan(
            compilation ?? throw new InvalidOperationException("The referenced assemblies were scanned already."),
            cancellationToken);
        compilation = null;
        return found;
    }

    /// <summary>
    /// True when <paramref name="assembly"/> references the assembly <paramref name="name"/>: skips the BCL and
    /// third-party packages.
    /// </summary>
    public static bool UsesAssembly(IAssemblySymbol assembly, string name) =>
        assembly.Modules.Any(module => module.ReferencedAssemblies.Any(reference => reference.Name == name));

    /// <summary>Equal when both hold the same reference instances in the same order.</summary>
    public sealed class Comparer : IEqualityComparer<ReferenceSet>
    {
        public static readonly Comparer Instance = new();

        public bool Equals(ReferenceSet? x, ReferenceSet? y)
        {
            if (x is null || y is null || x.References.Length != y.References.Length)
            {
                return ReferenceEquals(x, y);
            }

            for (var i = 0; i < x.References.Length; i++)
            {
                if (!ReferenceEquals(x.References[i], y.References[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public int GetHashCode(ReferenceSet obj) => obj.References.Length;
    }
}
