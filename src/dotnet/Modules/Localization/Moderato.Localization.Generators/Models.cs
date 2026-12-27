using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Generators;

internal sealed record ErrorModel(
    string FullyQualifiedName,
    string Name,
    string? Code,
    bool IsCodeConstant,
    LocationInfo CodeLocation,
    EquatableArray<ParameterModel> Parameters,
    bool IsReadable,
    int Depth
);

internal sealed record ParameterModel(
    string PropertyName,
    string Placeholder,
    string? EnumType,
    EquatableArray<string> EnumMembers,
    bool IsNullableEnum,
    IcuArgumentType? Format
);

internal sealed record LocaleFileModel(
    string Path,
    string Language,
    EquatableArray<LocaleEntry> Entries,
    EquatableArray<DiagnosticInfo> Diagnostics
);

internal sealed record LocaleEntry(
    string Key,
    string Pattern,
    LocationInfo KeyLocation,
    EquatableArray<PlaceholderInfo> Placeholders,
    bool IsValid
);

// One use of a placeholder: Simple = bare {name}, null = select.
internal sealed record PlaceholderInfo(string Name, LocationInfo Location, IcuArgumentType? Type);

internal sealed record MessagesModel(
    string Namespace,
    string ClassName,
    bool HasDomainError,
    EquatableArray<KeyModel> Keys,
    EquatableArray<ErrorModel> Errors
)
{
    public string HintName => $"{Namespace}.{ClassName}.g.cs";
}

internal sealed record KeyModel(string Identifier, string Key, string? Text);

internal sealed record MessagesResult(MessagesModel? Messages, EquatableArray<DiagnosticInfo> Diagnostics);

internal sealed record DiagnosticInfo(
    DiagnosticDescriptor Descriptor,
    LocationInfo Location,
    EquatableArray<string> Arguments)
{
    public static DiagnosticInfo Create(
        DiagnosticDescriptor descriptor,
        LocationInfo location,
        params string[] arguments) =>
        new(descriptor, location, new EquatableArray<string>(arguments));

    public Diagnostic ToDiagnostic() => Diagnostic.Create(Descriptor, Location.ToLocation(), [.. Arguments]);
}

// No syntax tree reference: it would pin old compilations.
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo From(Location location) =>
        new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

    public static LocationInfo In(string path, SourceText text, TextSpan span) =>
        new(path, span, text.Lines.GetLinePositionSpan(span));

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}
