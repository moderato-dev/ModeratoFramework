using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Moderato.Analyzers.Architecture;

/// <summary>
/// Assemblies Domain and Domain.Shared may see (ADR-0012: BCL-only packages): the shared framework
/// (everything from the Microsoft.NETCore.App reference pack, which on net11.0 includes the pruned
/// Microsoft.Extensions.*.Abstractions, Options and Primitives), well-known BCL names as a fallback, BCL
/// polyfills (<c>Microsoft.Bcl.*</c>), the level-0 Moderato packages (ADR-0042: named, plus every
/// <c>Moderato.*.Primitives</c>), <c>Moderato.Domain</c> and the layer packages of Domain.Shared, Domain and Contracts,
/// and the names listed in the .globalconfig key <c>moderato.domain_allowed_references</c> (comma separated; a trailing
/// <c>*</c> matches a prefix).
/// </summary>
internal sealed class BclOnlyReferences
{
    public const string OptionKey = "moderato.domain_allowed_references";

    private const string SharedFrameworkPack = "Microsoft.NETCore.App.Ref";

    private static readonly ImmutableHashSet<string> Names = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "mscorlib",
        "netstandard",
        "System",
        "WindowsBase",
        "Microsoft.CSharp",
        "Microsoft.VisualBasic",
        "Moderato.Results",
        "Moderato.StronglyTypedValues",
        "Moderato.StronglyTypedValues.Generators",
        "Moderato.Contracts",
        "Moderato.Localization.Generators",
        "Moderato.Domain",
        "Moderato.Layer.Domain.Shared",
        "Moderato.Layer.Domain",
        "Moderato.Layer.Contracts");

    // Every family's .Primitives package is level 0 (ADR-0042): a new family needs no list change.
    private const string FrameworkPrefix = "Moderato.";
    private const string PrimitivesSuffix = ".Primitives";

    private static readonly ImmutableArray<string> Prefixes =
        ImmutableArray.Create("System.", "Microsoft.VisualBasic.", "Microsoft.Win32.", "Microsoft.Bcl.");

    private readonly ImmutableArray<string> _extraNames;
    private readonly ImmutableArray<string> _extraPrefixes;

    private BclOnlyReferences(ImmutableArray<string> extraNames, ImmutableArray<string> extraPrefixes)
    {
        _extraNames = extraNames;
        _extraPrefixes = extraPrefixes;
    }

    public static BclOnlyReferences FromOption(string? value)
    {
        var names = ImmutableArray.CreateBuilder<string>();
        var prefixes = ImmutableArray.CreateBuilder<string>();
        foreach (var entry in (value ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = entry.Trim();
            if (trimmed.Length == 0)
                continue;

            if (trimmed[trimmed.Length - 1] == '*')
                prefixes.Add(trimmed.Substring(0, trimmed.Length - 1));
            else
                names.Add(trimmed);
        }

        return new BclOnlyReferences(names.ToImmutable(), prefixes.ToImmutable());
    }

    public bool IsAllowed(string name, bool isSharedFramework) =>
        isSharedFramework
        || Names.Contains(name)
        || (name.StartsWith(FrameworkPrefix, StringComparison.Ordinal) && name.EndsWith(
            PrimitivesSuffix,
            StringComparison.Ordinal))
        || StartsWithAny(name, Prefixes)
        || _extraNames.Contains(name, StringComparer.Ordinal)
        || StartsWithAny(name, _extraPrefixes);

    /// <summary>
    /// The reference comes from the Microsoft.NETCore.App reference pack (SDK packs folder or NuGet cache).
    /// </summary>
    public static bool IsSharedFramework(MetadataReference? reference) =>
        reference is PortableExecutableReference { FilePath: { } path }
        && path.IndexOf(SharedFrameworkPack, StringComparison.OrdinalIgnoreCase) >= 0;

    private static bool StartsWithAny(string name, ImmutableArray<string> prefixes)
    {
        foreach (var prefix in prefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
