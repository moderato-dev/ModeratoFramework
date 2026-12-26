using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.ProblemDetails.Validation;
using Moderato.Localization;
using Moderato.StronglyTypedValues.Json;

namespace Moderato.AspNetCore.ProblemDetails;

// Never echoes raw input: JSON reader messages quote it.
internal sealed class ProblemDetailsCustomizer(
    IOptions<ModeratoProblemDetailsOptions> options,
    IHostEnvironment? environment,
    IStringLocalizerFactory localizers,
    DomainErrorLocalizer errors
) : IConfigureOptions<ProblemDetailsOptions>
{
    internal const string InvalidBody = "The request body is not valid JSON for this request.";
    internal const string InvalidValue = "The value is not valid.";

    private static readonly AnnotationMessage InvalidField = new(
        "validation.invalid",
        new Dictionary<string, object?>(StringComparer.Ordinal));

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
        var exception = context.Exception;
        if (exception is BadHttpRequestException { InnerException: JsonException unreadable })
        {
            exception = unreadable;
            context.ProblemDetails = NameField(context.ProblemDetails, unreadable);
        }

        if (context.ProblemDetails is HttpValidationProblemDetails validation)
        {
            if (exception is ValueObjectJsonException invalid)
                DescribeInvalidValue(validation, invalid);

            HideReaderMessages(validation.Errors);
            NameFieldMessages(validation, context.HttpContext.RequestServices.GetService<AnnotationMessages>());
        }

        TranslateCode(context.ProblemDetails);

        if (exception is not null && IsExceptionDetailIncluded)
            context.ProblemDetails.Extensions[ProblemMembers.Exception] = new ExceptionDetail(
                exception.GetType().FullName ?? exception.GetType().Name,
                exception.Message,
                exception.StackTrace);
    }

    // Development throws on an unreadable body (RouteHandlerOptions.ThrowOnBadRequest): only the cause has the field.
    private static HttpValidationProblemDetails NameField(
        Microsoft.AspNetCore.Mvc.ProblemDetails problem,
        JsonException unreadable) =>
        new(new Dictionary<string, string[]>(StringComparer.Ordinal) { [unreadable.Path ?? "$"] = [InvalidValue] })
        {
            Type = problem.Type,
            Status = problem.Status,
            Detail = problem.Detail,
            Instance = problem.Instance,
            Extensions = problem.Extensions,
        };

    private bool IsExceptionDetailIncluded =>
        options.Value.IsExceptionDetailIncluded ?? environment?.IsDevelopment() == true;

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

    private void DescribeInvalidValue(HttpValidationProblemDetails problem, ValueObjectJsonException invalid)
    {
        var path = invalid.Path ?? "$";
        var localized = errors.Localize(invalid.Error);
        var field = path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : path;
        problem.Errors.Remove(path);
        problem.Errors[field] = [localized.Detail];
        problem.Extensions[ProblemMembers.FieldErrors] = FieldError.Of([field], localized);
        problem.Detail = localized.Detail;
        foreach (var (name, value) in ProblemFactory.Extensions(localized))
            problem.Extensions[name] = value;

        if (options.Value.ErrorTypeBaseUri is { } baseUri)
            problem.Type = ProblemTypes.Of(baseUri, localized.Code);
    }

    private void NameFieldMessages(HttpValidationProblemDetails problem, AnnotationMessages? annotations)
    {
        if (problem.Extensions.ContainsKey(ProblemMembers.FieldErrors))
            return;

        problem.Extensions[ProblemMembers.FieldErrors] = problem.Errors
            .Where(error => error.Key != "$")
            .SelectMany(
                error => error.Value.Select(text => Translate(error.Key, text, annotations?.Find(error.Key, text))))
            .ToArray();
    }

    private FieldError Translate(string field, string text, AnnotationMessage? message)
    {
        if (message is null && text == InvalidValue)
            message = InvalidField;

        return message is null
            ? new FieldError(field, MessageKey: null, Parameters: null, text)
            : new FieldError(
                field,
                message.Key,
                message.Parameters,
                _localizer[message.Key, message.Parameters].Value);
    }

    // System.Text.Json errors are keyed by JSON path ("$", "$.name") and quote input, CLR type names and positions.
    private static void HideReaderMessages(IDictionary<string, string[]> errors)
    {
        foreach (var key in errors.Keys.Where(key => key.StartsWith('$', StringComparison.Ordinal)).ToList())
            errors[key] = [key == "$" ? InvalidBody : InvalidValue];
    }

    private sealed record ExceptionDetail(string Type, string Message, string? StackTrace);
}

internal static class ProblemTypes
{
    public static string Of(Uri baseUri, string code) =>
        $"{baseUri.AbsoluteUri.TrimEnd('/')}/{Uri.EscapeDataString(code)}";
}
