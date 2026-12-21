using Microsoft.CodeAnalysis;

namespace Moderato.Localization.Generators;

/// <summary>
/// Per assembly with domain errors or locale files: one <c>&lt;Module&gt;Messages</c> class with the key constants, the
/// resource assembly and a reflection-free parameter reader for its <c>DomainError</c> records; plus build-time checks
/// of the errors against the base-language file and of every locale file (MODL001–MODL012). Emits nothing otherwise.
/// Locale files arrive as <c>AdditionalFiles</c> named <c>…/locales/&lt;language&gt;.json</c>; the base language is the
/// <c>ModeratoBaseLanguage</c> build property (default <c>en</c>).
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class MessagesGenerator : IIncrementalGenerator
{
    private const string DefaultBaseLanguage = "en";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var errors = context.SyntaxProvider
            .CreateSyntaxProvider(ErrorParser.IsCandidate, ErrorParser.Parse)
            .Where(static error => error is not null)
            .Select(static (error, _) => error!)
            .WithTrackingName(TrackingNames.Errors);

        var files = context.AdditionalTextsProvider
            .Select(static (file, _) => (File: file, Language: LocaleFileParser.LanguageOf(file.Path)))
            .Where(static file => file.Language is not null)
            .Select(
                static (file, cancellationToken) => LocaleFileParser.Parse(
                    file.File,
                    file.Language!,
                    cancellationToken))
            .WithTrackingName(TrackingNames.LocaleFiles);

        var baseLanguage = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue(
                "build_property.ModeratoBaseLanguage",
                out var language) && !string.IsNullOrWhiteSpace(language)
                ? language.Trim()
                : DefaultBaseLanguage);

        var compilation = context.CompilationProvider.Select(static (compilation, _) => (
            AssemblyName: compilation.AssemblyName ?? "Localization",
            HasDomainError: compilation.GetTypeByMetadataName("Moderato.Results.DomainError") is not null));

        var messages = errors.Collect()
            .Combine(files.Collect())
            .Combine(baseLanguage)
            .Combine(compilation)
            .Select(static (input, _) => MessagesBuilder.Build(
                input.Left.Left.Left,
                input.Left.Left.Right,
                input.Left.Right,
                input.Right.AssemblyName,
                input.Right.HasDomainError))
            .WithTrackingName(TrackingNames.Messages);

        context.RegisterSourceOutput(messages, static (output, result) =>
        {
            foreach (var diagnostic in result.Diagnostics)
            {
                output.ReportDiagnostic(diagnostic.ToDiagnostic());
            }

            if (result.Messages is { } model)
            {
                output.AddSource(model.HintName, SourceWriter.Messages(model));
            }
        });
    }

    /// <summary>Step names for incrementality tests.</summary>
    internal static class TrackingNames
    {
        public const string Errors = nameof(Errors);
        public const string LocaleFiles = nameof(LocaleFiles);
        public const string Messages = nameof(Messages);
    }
}
