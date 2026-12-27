using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Moderato.Localization;
using Moderato.Results;
using MvcProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Moderato.AspNetCore.ProblemDetails;

internal sealed class ProblemFactory(
    DomainErrorLocalizer localizer,
    IOptions<ModeratoProblemDetailsOptions> options
) : IProblemFactory
{
    public IResult From<TError>(TError domainError)
        where TError : notnull
    {
        var error = DomainError.From(domainError);
        return Problem(error, StatusOf(error), []);
    }

    public IResult From<TError>(TError domainError, string field, params string[] otherFields)
        where TError : notnull
    {
        var error = DomainError.From(domainError);
        return Problem(error, StatusOf(error), Named(field, otherFields));
    }

    public IResult Create<TError>(TError domainError, int statusCode)
        where TError : notnull =>
        Problem(DomainError.From(domainError), statusCode, []);

    public IResult Create<TError>(TError domainError, int statusCode, string field, params string[] otherFields)
        where TError : notnull =>
        Problem(DomainError.From(domainError), statusCode, Named(field, otherFields));

    public IResult Validation<TError>(TError domainError, string field, params string[] otherFields)
        where TError : notnull
    {
        var fields = Named(field, otherFields);

        var error = DomainError.From(domainError);
        var localized = localizer.Localize(error);
        var extensions = Extensions(localized);
        extensions[ProblemMembers.FieldErrors] = FieldError.Of(fields, localized);
        return TypedResults.ValidationProblem(
            fields.ToDictionary(
                name => name,
                _ => new[] { localized.Detail },
                StringComparer.Ordinal),
            detail: localized.Detail,
            type: TypeOf(error),
            extensions: extensions);
    }

    private ProblemHttpResult Problem(DomainError error, int statusCode, string[] fields)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(statusCode, StatusCodes.Status400BadRequest);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(statusCode, 599);

        var localized = localizer.Localize(error);
        var problem = new MvcProblemDetails { Status = statusCode, Type = TypeOf(error), Detail = localized.Detail };
        foreach (var (name, value) in Extensions(localized))
            problem.Extensions[name] = value;

        if (fields.Length > 0)
            problem.Extensions[ProblemMembers.FieldErrors] = FieldError.Of(fields, localized);

        return TypedResults.Problem(problem);
    }

    private static string[] Named(string field, string[] otherFields)
    {
        ArgumentNullException.ThrowIfNull(otherFields);
        string[] fields = [.. new[] { field }.Concat(otherFields).Distinct(StringComparer.Ordinal)];
        foreach (var name in fields)
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(field));

        return fields;
    }

    private static int StatusOf(DomainError error) => error switch
    {
        StaleVersionError => StatusCodes.Status412PreconditionFailed,
        NotFoundError => StatusCodes.Status404NotFound,
        InvalidReferenceError => StatusCodes.Status422UnprocessableEntity,
        StateConflictError => StatusCodes.Status409Conflict,
        RuleViolationError => StatusCodes.Status422UnprocessableEntity,
        InvalidError => StatusCodes.Status400BadRequest,
        ConcurrencyError => StatusCodes.Status409Conflict,
        _ => throw new ArgumentException(
            $"{error.GetType().Name} derives from no error kind (NotFoundError, InvalidReferenceError, "
            + "StateConflictError, RuleViolationError, InvalidError, ConcurrencyError): MOD0107.",
            nameof(error)),
    };

    private string? TypeOf(DomainError error) =>
        options.Value.ErrorTypeBaseUri is { } baseUri ? ProblemTypes.Of(baseUri, error.Code) : null;

    internal static Dictionary<string, object?> Extensions(LocalizedDomainError localized) =>
        new(StringComparer.Ordinal)
        {
            [ProblemMembers.Code] = localized.Code,
            [ProblemMembers.MessageKey] = localized.MessageKey,
            [ProblemMembers.Parameters] = localized.Parameters,
        };
}
