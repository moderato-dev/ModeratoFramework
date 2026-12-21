using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moderato.Localization;
using Moderato.StronglyTypedValues.Json;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>
/// Runs for every problem ASP.NET Core writes: never echoes raw input (JSON reader messages), adds the exception only
/// where enabled, and gives a problem that carries only a <c>code</c> (framework packages: ETags, Idempotency,
/// MultiTenancy) the shape of a business error, and names the field of an invalid value object in a JSON body.
/// <c>traceId</c> is added by ASP.NET Core itself.
/// </summary>
internal sealed class ProblemDetailsCustomizer(
    IOptions<ModeratoProblemDetailsOptions> options,
    IHostEnvironment? environment,
    IStringLocalizerFactory localizers,
    DomainErrorLocalizer errors
) : IConfigureOptions<ProblemDetailsOptions>
{
    internal const string InvalidBody = "The request body is not valid JSON for this request.";
    internal const string InvalidValue = "The value is not valid.";

    private readonly IStringLocalizer _localizer = localizers.Create(typeof(ProblemDetailsCustomizer));

    public void Configure(ProblemDetailsOptions options)
    {
        var previous = options.CustomizeProblemDetails;
        options.CustomizeProblemDetails = context =>
        {
            previous?.Invoke(context);
            Customize(context);
        };
    }

    private void Customize(ProblemDetailsContext context)
    {
        if (context.ProblemDetails is HttpValidationProblemDetails validation)
        {
            if (context.Exception is ValueObjectJsonException invalid)
                DescribeInvalidValue(validation, invalid);

            HideReaderMessages(validation.Errors);
        }

        TranslateCode(context.ProblemDetails);

        if (context.Exception is { } exception && IsExceptionDetailIncluded)
            context.ProblemDetails.Extensions[ProblemMembers.Exception] = new ExceptionDetail(
                exception.GetType().FullName ?? exception.GetType().Name,
                exception.Message,
                exception.StackTrace);
    }

    private bool IsExceptionDetailIncluded =>
        options.Value.IsExceptionDetailIncluded ?? environment?.IsDevelopment() == true;

    /// <summary>
    /// A problem with a <c>code</c> but no <c>messageKey</c> (written without <see cref="IProblemFactory"/>): the code
    /// is the translation key, the <c>parameters</c> extension (if any) its arguments. A missing translation keeps the
    /// written detail.
    /// </summary>
    private void TranslateCode(Microsoft.AspNetCore.Mvc.ProblemDetails problem)
    {
        var extensions = problem.Extensions;
        if (extensions.ContainsKey(ProblemMembers.MessageKey)
            || !extensions.TryGetValue(ProblemMembers.Code, out var value)
            || value is not string { Length: > 0 } code)
        {
            return;
        }

        var parameters = extensions.TryGetValue(
            ProblemMembers.Parameters,
            out var given) && given is IEnumerable<KeyValuePair<string, object?>> pairs
            ? pairs.ToDictionary(StringComparer.Ordinal)
            : new Dictionary<string, object?>(StringComparer.Ordinal);
        var text = parameters.Count > 0
            ? _localizer[code, (IReadOnlyDictionary<string, object?>)parameters]
            : _localizer[code];
        if (!text.ResourceNotFound)
            problem.Detail = text.Value;

        extensions[ProblemMembers.MessageKey] = code;
        extensions[ProblemMembers.Parameters] = parameters;
        if (options.Value.ErrorTypeBaseUri is { } baseUri)
            problem.Type = ProblemTypes.Of(baseUri, code);
    }

    /// <summary>
    /// A value object's converter rejected a body value: the error's translation under the field's JSON path without
    /// <c>$.</c> (<c>$.holder.name</c> → <c>holder.name</c>), plus <c>code</c>, <c>messageKey</c> and
    /// <c>parameters</c>.
    /// </summary>
    private void DescribeInvalidValue(HttpValidationProblemDetails problem, ValueObjectJsonException invalid)
    {
        var path = invalid.Path ?? "$";
        var localized = errors.Localize(invalid.Error);
        problem.Errors.Remove(path);
        problem.Errors[path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : path] = [localized.Detail];
        problem.Detail = localized.Detail;
        foreach (var (name, value) in ProblemFactory.Extensions(localized))
            problem.Extensions[name] = value;

        if (options.Value.ErrorTypeBaseUri is { } baseUri)
            problem.Type = ProblemTypes.Of(baseUri, localized.Code);
    }

    // System.Text.Json errors are keyed by JSON path ("$", "$.name") and quote input, CLR type names and positions.
    private static void HideReaderMessages(IDictionary<string, string[]> errors)
    {
        foreach (var key in errors.Keys.Where(key => key.StartsWith('$', StringComparison.Ordinal)).ToList())
            errors[key] = [key == "$" ? InvalidBody : InvalidValue];
    }

    private sealed record ExceptionDetail(string Type, string Message, string? StackTrace);
}

/// <summary>The problem <c>type</c> of a code: the documentation base URI plus the code.</summary>
internal static class ProblemTypes
{
    public static string Of(Uri baseUri, string code) =>
        $"{baseUri.AbsoluteUri.TrimEnd('/')}/{Uri.EscapeDataString(code)}";
}
