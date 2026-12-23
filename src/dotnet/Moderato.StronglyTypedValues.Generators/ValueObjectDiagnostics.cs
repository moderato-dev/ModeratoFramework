using Microsoft.CodeAnalysis;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>
/// Misuse of <c>[ValueObject&lt;TValue&gt;]</c>. Errors: the value object is not generated. MODVO007 is information:
/// the value object is generated, the error kind is worth a second look.
/// </summary>
internal static class ValueObjectDiagnostics
{
    private const string Category = "Moderato.StronglyTypedValues";

    public static readonly DiagnosticDescriptor NotPartial = Create(
        "MODVO001",
        "Value object must be partial",
        "Value object '{0}' must be declared partial so the generator can add its members");

    public static readonly DiagnosticDescriptor NotReadonlyRecordStruct = Create(
        "MODVO002",
        "Value object must be a readonly record struct",
        "Value object '{0}' must be a readonly partial record struct");

    public static readonly DiagnosticDescriptor UnsupportedValueType = Create(
        "MODVO003",
        "Unsupported underlying type",
        "Value object '{0}' wraps '{1}', which is not supported; use string, int, long, decimal, Guid or DateOnly");

    public static readonly DiagnosticDescriptor NotGeneratorOwned = Create(
        "MODVO004",
        "The generator owns the constructor and Value",
        "Value object '{0}' must not declare a parameter list, a constructor or instance state: the generator writes "
        + "the private constructor and Value, so neither new nor with bypasses Validate");

    public static readonly DiagnosticDescriptor NotTopLevel = Create(
        "MODVO005",
        "Value object must be a top-level, non-generic, non-file-local type",
        "Value object '{0}' must be a top-level, non-generic, non-file-local type so the catalog can reference it");

    public static readonly DiagnosticDescriptor MissingValidate = Create(
        "MODVO006",
        "Value object needs Validate returning a domain error",
        "Value object '{0}' must declare 'private static TError? Validate({1} value)' where TError is a record "
        + "deriving from an error kind (usually InvalidError)");

    public static readonly DiagnosticDescriptor NotInvalidError = Create(
        "MODVO007",
        "Validate returns an error that is not an InvalidError",
        "Value object '{0}' validates with '{1}', which is not an InvalidError: an invalid format is usually "
        + "InvalidError (400)",
        DiagnosticSeverity.Info);

    public static readonly DiagnosticDescriptor WrongNormalize = Create(
        "MODVO008",
        "Normalize has the wrong signature",
        "Value object '{0}' declares Normalize, but not as 'private static {1} Normalize({1} value)': it would never "
        + "run");

    private static DiagnosticDescriptor Create(
        string id,
        string title,
        string message,
        DiagnosticSeverity severity = DiagnosticSeverity.Error) =>
        new(
            id,
            title,
            message,
            Category,
            severity,
            isEnabledByDefault: true,
            description: "Value objects: [ValueObject<string>] public readonly partial record struct EmailAddress { "
                + "private static CustomerErrors.InvalidEmailAddress? Validate(string value) => ...; }",
            helpLinkUri: HelpLinks.For("Moderato.StronglyTypedValues.Generators", id));
}
