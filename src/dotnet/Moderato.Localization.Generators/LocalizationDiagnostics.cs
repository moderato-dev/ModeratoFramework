using Microsoft.CodeAnalysis;

namespace Moderato.Localization.Generators;

// ADR-0009: the build fails on a missing key, a wrong placeholder or invalid ICU.
internal static class LocalizationDiagnostics
{
    private const string Category = "Moderato.Localization";

    public static readonly DiagnosticDescriptor NonConstantCode = Create(
        "MODL001",
        "Domain error code is not a compile-time constant",
        "Domain error '{0}' must pass a constant code to its base constructor, e.g. : "
        + "RuleViolationError(\"area.code\"); the code is the translation key",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor MissingKey = Create(
        "MODL002",
        "Domain error code has no key in the base-language file",
        "Domain error '{0}' has code '{1}', but no locales/{2}.json of this project defines that key",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor UnknownErrorPlaceholder = Create(
        "MODL003",
        "Message uses a placeholder the domain error does not have",
        "Message '{0}' uses placeholder {{{1}}}, but domain error '{2}' has no such property; its parameters: {3}",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor UnusedErrorParameter = Create(
        "MODL004",
        "Domain error parameter is not used in its message",
        "Parameter '{0}' of domain error '{1}' is not used in message '{2}' ({3})",
        DiagnosticSeverity.Info);

    public static readonly DiagnosticDescriptor InvalidMessage = Create(
        "MODL005",
        "Invalid ICU message",
        "Message '{0}' ({1}) is not valid ICU at position {2}: {3}",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor ExtraKey = Create(
        "MODL006",
        "Translation key is not in the base-language file",
        "Key '{0}' in '{1}' does not exist in the base language '{2}'; add it there first or remove it",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor MissingTranslation = Create(
        "MODL007",
        "Key has no translation",
        "Key '{0}' has no translation in '{1}' (the runtime falls back to '{2}')",
        DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor UnknownTranslationPlaceholder = Create(
        "MODL008",
        "Translation uses a placeholder the base message does not have",
        "Translation '{0}' ({1}) uses placeholder {{{2}}}, which the base message ({3}) does not have",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor DuplicateKey = Create(
        "MODL009",
        "Duplicate key",
        "Key '{0}' ({1}) is defined more than once; also in {2}",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor InvalidFile = Create(
        "MODL010",
        "Locale file is not a flat JSON object of strings",
        "Locale file is not a flat JSON object of strings: {0}",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor DuplicateCode = Create(
        "MODL011",
        "Two domain errors use the same code",
        "Domain errors '{0}' and '{1}' both use code '{2}'; a code identifies one error and its parameters",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor MissingBaseFile = Create(
        "MODL012",
        "No base-language locale file",
        "The project has locale files but none for the base language '{0}' (locales/{0}.json); add it or set "
        + "<ModeratoBaseLanguage>",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor UnformattedPlaceholder = Create(
        "MODL013",
        "Number or date in a message without its format",
        "Message '{0}' ({1}) shows {{{2}}} without a format, which the browser formats differently; write "
        + "{{{2}, {3}}}",
        DiagnosticSeverity.Error);

    public static readonly DiagnosticDescriptor PoundInSelect = Create(
        "MODL014",
        "'#' in a select inside a plural",
        "Message '{0}' ({1}) uses '#' in a select inside a plural, which the browser shows as text; put the plural "
        + "inside the select, or write {{name, number}}",
        DiagnosticSeverity.Error);

    private static DiagnosticDescriptor Create(string id, string title, string message, DiagnosticSeverity severity) =>
        new(
            id,
            title,
            message,
            Category,
            severity,
            isEnabledByDefault: true,
            description: "Locale files: JSON, flat keys, ICU MessageFormat, one file per module/feature per language "
                + "(locales/<language>.json).",
            helpLinkUri: HelpLinks.For("Moderato.Localization.Generators", id));
}
