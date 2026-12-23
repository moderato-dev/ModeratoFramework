using System.Globalization;
using Microsoft.Extensions.Options;
using Moderato.Results;

namespace Moderato.Localization;

/// <summary>
/// Translates a <see cref="DomainError"/>: key = <see cref="DomainError.Code"/>, parameters = the error's typed
/// properties, read by the generated <c>&lt;Module&gt;Messages.GetParameters</c> registered with
/// <see cref="ModeratoLocalizationOptions.AddResources"/> (no reflection). For ProblemDetails and logging.
/// </summary>
/// <param name="factory">The localizer factory (shared catalog).</param>
/// <param name="options">The registered parameter readers.</param>
public sealed class DomainErrorLocalizer(
    JsonStringLocalizerFactory factory,
    IOptions<ModeratoLocalizationOptions> options
)
{
    private static readonly IReadOnlyDictionary<string, object?> NoParameters = new Dictionary<string, object?>(
        StringComparer.Ordinal);

    /// <summary>
    /// Translates <paramref name="error"/>; never throws for a missing key (the code is shown instead).
    /// </summary>
    /// <param name="error">The error; for a union use <see cref="DomainError.From{TError}(TError)"/> first.</param>
    /// <param name="culture">The culture; <see cref="CultureInfo.CurrentUICulture"/> when
    /// <see langword="null"/>.</param>
    /// <returns>Code, message key, parameters and the translated text.</returns>
    public LocalizedDomainError Localize(DomainError error, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(error);
        var parameters = ReadParameters(error);
        var text = factory.Translator.Translate(error.Code, parameters, culture ?? CultureInfo.CurrentUICulture);
        return new LocalizedDomainError(error.Code, error.Code, parameters, text.Value, text.ResourceNotFound);
    }

    private IReadOnlyDictionary<string, object?> ReadParameters(DomainError error)
    {
        foreach (var read in options.Value.ErrorParameters)
        {
            if (read(error) is { } parameters)
            {
                return parameters;
            }
        }

        return FrameworkParameters(error) ?? NoParameters;
    }

    // The errors of Moderato.Results, translated by this package's own locale files.
    private static Dictionary<string, object?>? FrameworkParameters(DomainError error) => error switch
    {
        StaleVersionError e => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["expected"] = e.Expected,
            ["actual"] = e.Actual
        },
        _ => null,
    };
}

/// <summary>
/// A translated <see cref="DomainError"/>: the ProblemDetails extensions <c>code</c>, <c>messageKey</c>,
/// <c>parameters</c> and <c>detail</c>.
/// </summary>
/// <param name="Code">The error code (<c>area.code</c>).</param>
/// <param name="MessageKey">The translation key; equal to <paramref name="Code"/>.</param>
/// <param name="Parameters">The typed parameters by camelCase placeholder name (enums as camelCase select
/// keys).</param>
/// <param name="Detail">The translated text; the key when <paramref name="IsResourceNotFound"/>.</param>
/// <param name="IsResourceNotFound">No translation exists for the key in any language of the culture chain.</param>
public sealed record LocalizedDomainError(
    string Code,
    string MessageKey,
    IReadOnlyDictionary<string, object?> Parameters,
    string Detail,
    bool IsResourceNotFound
);
