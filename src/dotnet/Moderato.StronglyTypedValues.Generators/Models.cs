using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.StronglyTypedValues.Generators;

internal enum IdValueKind
{
    Int32,
    Int64,
    Guid,
    String,
    Decimal,
    DateOnly,
}

// A copy of Moderato.StronglyTypedValues.GuidKind: the generator cannot reference the runtime package (test:
// MirroringTheGuidKind).
internal enum IdGuidKind
{
    None = 0,
    V4 = 1,
    V7 = 2,
    SqlServerSequential = 3,
}

// No symbols or syntax: they would break the pipeline's cache.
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

internal sealed record IdCandidate(IdModel? Id, EquatableArray<DiagnosticInfo> Diagnostics);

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

internal sealed record ValueObjectCandidate(ValueObjectModel? ValueObject, EquatableArray<DiagnosticInfo> Diagnostics);

internal sealed record CatalogEntry(
    string FullyQualifiedName,
    IdValueKind Kind,
    string? Owner,
    bool IsValueObject
);

internal sealed record CatalogModel(string Namespace, string ClassName, EquatableArray<CatalogEntry> Entries)
{
    public string HintName => $"{Namespace}.{ClassName}.g.cs";
}

internal sealed record DiagnosticInfo(
    DiagnosticDescriptor Descriptor,
    LocationInfo Location,
    EquatableArray<string> Arguments)
{
    public Diagnostic ToDiagnostic() => Diagnostic.Create(Descriptor, Location.ToLocation(), [.. Arguments]);
}

// No syntax tree reference: it would pin old compilations.
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo From(Location location) =>
        new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}
