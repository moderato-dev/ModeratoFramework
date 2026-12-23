using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.Localization.Generators;

/// <summary>
/// A <c>DomainError</c> record of this compilation, reduced to what the checks and the writer need (no symbols).
/// </summary>
/// <param name="FullyQualifiedName">The type, <c>global::</c>-qualified.</param>
/// <param name="Name">The type name, for messages.</param>
/// <param name="Code">The constant code; <see langword="null"/> when not constant or inherited from another
/// assembly.</param>
/// <param name="IsCodeConstant"><see langword="false"/> reports MODL001.</param>
/// <param name="CodeLocation">The code argument (or the type name).</param>
/// <param name="Parameters">The public instance properties other than <c>Code</c>.</param>
/// <param name="IsReadable">Accessible and non-generic: the parameter reader can name it.</param>
/// <param name="Depth">Inheritance depth below <c>DomainError</c>: deeper types are matched first.</param>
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

/// <summary>A domain error property and its placeholder; enums carry their members for camelCase select keys.</summary>
internal sealed record ParameterModel(
    string PropertyName,
    string Placeholder,
    string? EnumType,
    EquatableArray<string> EnumMembers,
    bool IsNullableEnum
);

/// <summary>A locale file: <c>…/locales/&lt;language&gt;.json</c>.</summary>
internal sealed record LocaleFileModel(
    string Path,
    string Language,
    EquatableArray<LocaleEntry> Entries,
    EquatableArray<DiagnosticInfo> Diagnostics
);

/// <summary>One translation, already ICU-parsed: placeholders, or the syntax error.</summary>
internal sealed record LocaleEntry(
    string Key,
    string Pattern,
    LocationInfo KeyLocation,
    EquatableArray<PlaceholderInfo> Placeholders,
    bool IsValid
);

/// <summary>A placeholder name and where it first appears.</summary>
internal sealed record PlaceholderInfo(string Name, LocationInfo Location);

/// <summary>The generated class.</summary>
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

/// <summary>A key constant: identifier, key and base-language text (for the XML doc).</summary>
internal sealed record KeyModel(string Identifier, string Key, string? Text);

/// <summary>What the combine step produces: the class to write (if any) and every diagnostic.</summary>
internal sealed record MessagesResult(MessagesModel? Messages, EquatableArray<DiagnosticInfo> Diagnostics);

/// <summary>Equatable diagnostic data; becomes a <see cref="Diagnostic"/> only in the output step.</summary>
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

/// <summary>Equatable location: no syntax tree reference, so it does not pin old compilations.</summary>
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo From(Location location) =>
        new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

    public static LocationInfo In(string path, SourceText text, TextSpan span) =>
        new(path, span, text.Lines.GetLinePositionSpan(span));

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}
