using Microsoft.CodeAnalysis;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>
/// Misuse of <c>[StronglyTypedId]</c>. Errors: an ID that is not generated would fail later in less obvious places.
/// </summary>
internal static class IdDiagnostics
{
    private const string Category = "Moderato.StronglyTypedValues";

    public static readonly DiagnosticDescriptor NotPartial = Create(
        "MODID001",
        "ID must be partial",
        "ID '{0}' must be declared partial so the generator can add IId and IParsable");

    public static readonly DiagnosticDescriptor NotReadonlyRecordStruct = Create(
        "MODID002",
        "ID must be a readonly record struct",
        "ID '{0}' must be a readonly partial record struct");

    public static readonly DiagnosticDescriptor UnsupportedValueType = Create(
        "MODID003",
        "Unsupported underlying type",
        "ID '{0}' wraps '{1}', which is not supported; use int, long, Guid or string");

    public static readonly DiagnosticDescriptor NotSingleValue = Create(
        "MODID004",
        "ID must have exactly one property, the positional Value",
        "ID '{0}' must declare exactly one positional parameter named 'Value' and no other instance properties or "
        + "fields");

    public static readonly DiagnosticDescriptor NotTopLevel = Create(
        "MODID005",
        "ID must be a top-level, non-generic, non-file-local type",
        "ID '{0}' must be a top-level, non-generic, non-file-local type so the catalog can reference it");

    public static readonly DiagnosticDescriptor MissingGuidKind = Create(
        "MODID006",
        "Guid ID must state a defined GuidKind",
        "Guid ID '{0}' must state a defined GuidKind: [StronglyTypedId(GuidKind.V4)], (GuidKind.V7) or "
        + "(GuidKind.SqlServerSequential)");

    public static readonly DiagnosticDescriptor GuidKindWithoutGuid = Create(
        "MODID007",
        "GuidKind only applies to a Guid ID",
        "ID '{0}' does not wrap a Guid; remove the GuidKind from [StronglyTypedId]");

    public static readonly DiagnosticDescriptor GuidKindWithOwner = Create(
        "MODID008",
        "An ID owned elsewhere takes no GuidKind",
        "ID '{0}' names an Owner, so another party makes its values; remove the GuidKind from [StronglyTypedId]");

    public static readonly DiagnosticDescriptor EmptyOwner = Create(
        "MODID009",
        "Owner must name a module or system",
        "ID '{0}' has an empty Owner; name the module (\"reservations\") or system (\"psp\") that assigns it, or "
        + "remove Owner");

    private static DiagnosticDescriptor Create(string id, string title, string message) =>
        new(
            id,
            title,
            message,
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Strongly typed IDs: [StronglyTypedId] public readonly partial record struct CustomerId(long "
                + "Value);",
            helpLinkUri: HelpLinks.For("Moderato.StronglyTypedValues.Generators", id));
}
