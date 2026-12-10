using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moderato.Localization;
using Moderato.Results;
using MvcProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>Builds the problems; ASP.NET Core writes them (<c>IProblemDetailsService</c> adds <c>traceId</c>).</summary>
internal sealed class ProblemFactory(DomainErrorLocalizer localizer, IOptions<ModeratoProblemDetailsOptions> options) : IProblemFactory
{
    public IResult Create<TError>(TError domainError, int statusCode)
        where TError : notnull
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(statusCode, StatusCodes.Status400BadRequest);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(statusCode, 599);

        var error = DomainError.From(domainError);
        var localized = localizer.Localize(error);
        var problem = new MvcProblemDetails { Status = statusCode, Type = TypeOf(error), Detail = localized.Detail };
        foreach (var (name, value) in Extensions(localized))
            problem.Extensions[name] = value;

        return TypedResults.Problem(problem);
    }

    public IResult Validation<TError>(TError domainError, string field)
        where TError : notnull
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);

        var error = DomainError.From(domainError);
        var localized = localizer.Localize(error);
        return TypedResults.ValidationProblem(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [localized.Detail] },
            detail: localized.Detail,
            type: TypeOf(error),
            extensions: Extensions(localized));
    }

    private string? TypeOf(DomainError error) =>
        options.Value.ErrorTypeBaseUri is { } baseUri
            ? $"{baseUri.AbsoluteUri.TrimEnd('/')}/{Uri.EscapeDataString(error.Code)}"
            : null;

    private static Dictionary<string, object?> Extensions(LocalizedDomainError localized) => new(StringComparer.Ordinal)
    {
        [ProblemMembers.Code] = localized.Code,
        [ProblemMembers.MessageKey] = localized.MessageKey,
        [ProblemMembers.Parameters] = localized.Parameters,
    };
}
