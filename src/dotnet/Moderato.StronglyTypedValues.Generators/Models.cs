using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>
/// Underlying value types: an ID wraps <c>int</c>, <c>long</c>, <c>Guid</c> or <c>string</c>; a value object also
/// <c>decimal</c> and <c>DateOnly</c>.
/// </summary>
internal enum IdValueKind
{
    Int32,
    Int64,
    Guid,
    String,
    Decimal,
    DateOnly,
}

/// <summary>
/// How a Guid ID makes new values: a copy of <c>Moderato.StronglyTypedValues.GuidKind</c> (same names and values; the
/// generator cannot reference the runtime package), plus <see cref="None"/> for other IDs. Kept in sync by the test
/// <c>MirroringTheGuidKind</c>.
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
/// <paramref name="Owner"/> is set for an ID assigned elsewhere (ADR-0043). <paramref name="GeneratesNew"/> is false
/// for non-Guid IDs, owned IDs and when the author wrote a member named <c>New</c>;
/// <paramref name="GeneratesJsonConverter"/> is false when the author put a <c>[JsonConverter]</c> on the type.
/// </summary>
internal sealed record IdModel(
    string? Namespace,
    string Name,
    string Accessibility,
    string FullyQualifiedName,
    IdValueKind Kind,
    IdGuidKind GuidKind,
    string? Owner,
    bool GeneratesNew,
    bool GeneratesJsonConverter
)
{
    public string HintName => Namespace is null ? $"{Name}.g.cs" : $"{Namespace}.{Name}.g.cs";
}

/// <summary>
/// Outcome of inspecting one <c>[StronglyTypedId]</c> type: the model when valid, otherwise its diagnostics.
/// </summary>
internal sealed record IdCandidate(IdModel? Id, EquatableArray<DiagnosticInfo> Diagnostics);

/// <summary>
/// A valid value object: <paramref name="ErrorType"/> is the fully qualified return type of the author's
/// <c>Validate</c>; <paramref name="AuthorMembers"/> the member names the author wrote (never generated).
/// </summary>
internal sealed record ValueObjectModel(
    string? Namespace,
    string Name,
    string Accessibility,
    string FullyQualifiedName,
    IdValueKind Kind,
    string ErrorType,
    bool HasNormalize,
    EquatableArray<string> AuthorMembers,
    bool GeneratesJsonConverter
)
{
    public string HintName => Namespace is null ? $"{Name}.g.cs" : $"{Namespace}.{Name}.g.cs";

    public bool Generates(string member) => !AuthorMembers.Contains(member);
}

/// <summary>
/// Outcome of inspecting one <c>[ValueObject]</c> type: the model unless an error was found, plus its diagnostics.
/// </summary>
internal sealed record ValueObjectCandidate(ValueObjectModel? ValueObject, EquatableArray<DiagnosticInfo> Diagnostics);

/// <summary>One catalog line: an ID (with its owner) or a value object.</summary>
internal sealed record CatalogEntry(
    string FullyQualifiedName,
    IdValueKind Kind,
    string? Owner,
    bool IsValueObject
);

/// <summary>The assembly's catalog.</summary>
internal sealed record CatalogModel(string Namespace, string ClassName, EquatableArray<CatalogEntry> Entries)
{
    public string HintName => $"{Namespace}.{ClassName}.g.cs";
}

/// <summary>Equatable diagnostic data; becomes a <see cref="Diagnostic"/> only in the output step.</summary>
internal sealed record DiagnosticInfo(
    DiagnosticDescriptor Descriptor,
    LocationInfo Location,
    EquatableArray<string> Arguments)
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
