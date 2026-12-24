using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Moderato.Modularity.Generators;

// References are immutable: the same instances mean the same content, so an edit in the project's source leaves the
// scan cached. A pipeline value must not keep a Compilation alive.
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

    public static bool UsesAssembly(IAssemblySymbol assembly, string name) =>
        assembly.Modules.Any(module => module.ReferencedAssemblies.Any(reference => reference.Name == name));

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
