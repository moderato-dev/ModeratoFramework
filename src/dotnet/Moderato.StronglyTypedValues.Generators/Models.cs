using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>Underlying value types an ID can wrap.</summary>
internal enum IdValueKind
{
    Int32,
    Int64,
    Guid,
    String,
}

/// <summary>
/// How a Guid ID makes new values: a copy of <c>Moderato.StronglyTypedValues.GuidKind</c> (same names and values; the generator cannot reference
/// the runtime package), plus <see cref="None"/> for other IDs. Kept in sync by the test <c>MirroringTheGuidKind</c>.
/// </summary>
internal enum IdGuidKind
{
    None = 0,
    V4 = 1,
    V7 = 2,
    SqlServerSequential = 3,
}

/// <summary>
/// A valid ID, reduced to what the source writers need (no symbols or syntax: keeps the pipeline cacheable).
/// <paramref name="Owner"/> is set for an ID assigned elsewhere (ADR-0043). <paramref name="GeneratesNew"/> is false for non-Guid
/// IDs, owned IDs and when the author wrote a member named <c>New</c>;
/// <paramref name="GeneratesJsonConverter"/> is false when the author put a <c>[JsonConverter]</c> on the type.
/// </summary>
internal sealed record IdModel(string? Namespace, string Name, string Accessibility, string FullyQualifiedName, IdValueKind Kind, IdGuidKind GuidKind, string? Owner, bool GeneratesNew, bool GeneratesJsonConverter)
{
    public string HintName => Namespace is null ? $"{Name}.g.cs" : $"{Namespace}.{Name}.g.cs";
}

/// <summary>Outcome of inspecting one <c>[StronglyTypedId]</c> type: the model when valid, otherwise its diagnostics.</summary>
internal sealed record IdCandidate(IdModel? Id, EquatableArray<DiagnosticInfo> Diagnostics);

/// <summary>The assembly's catalog.</summary>
internal sealed record CatalogModel(string Namespace, string ClassName, EquatableArray<IdModel> Ids)
{
    public string HintName => $"{Namespace}.{ClassName}.g.cs";
}

/// <summary>Equatable diagnostic data; becomes a <see cref="Diagnostic"/> only in the output step.</summary>
internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo Location, EquatableArray<string> Arguments)
{
    public Diagnostic ToDiagnostic() => Diagnostic.Create(Descriptor, Location.ToLocation(), [.. Arguments]);
}

/// <summary>Equatable location: no syntax tree reference, so it does not pin old compilations.</summary>
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo From(Location location) =>
        new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}
