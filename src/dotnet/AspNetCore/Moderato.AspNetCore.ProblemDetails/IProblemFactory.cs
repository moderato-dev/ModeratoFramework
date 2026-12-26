using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>Turns a business error into Problem Details (RFC 9457), the only wire shape of an error: the translated
/// <c>detail</c> plus the extensions <c>code</c>, <c>messageKey</c>, <c>parameters</c> and, when written,
/// <c>traceId</c>. Map by kind with <c>error =&gt; problems.From(error)</c>; override single errors in a switch, e.g.
/// to name the field: <c>AccountErrors.InvalidName e =&gt; problems.Validation(e, nameof(OpenAccountRequest.Name)), _
/// =&gt; problems.From(error)</c>. A field is the path in the request: <c>Name</c>, <c>Zones[1].Name</c>.</summary>
public interface IProblemFactory
{
    /// <summary>A problem whose status follows the error kind: <c>NotFoundError</c> 404, <c>InvalidReferenceError</c>
    /// 422, <c>StateConflictError</c> 409, <c>RuleViolationError</c> 422, <c>InvalidError</c> 400,
    /// <c>ConcurrencyError</c> 409 (<c>StaleVersionError</c> 412: only <c>If-Match</c> causes it).</summary>
    /// <exception cref="ArgumentException">The error derives from no error kind (MOD0107), or is not a domain
    /// error.</exception>
    IResult From<TError>(TError domainError)
        where TError : notnull;

    /// <summary>As <see cref="From{TError}(TError)"/>, for a rule about <paramref name="field"/> and
    /// <paramref name="otherFields"/>: a form shows the message there too.</summary>
    /// <returns>The result that writes the problem.</returns>
    IResult From<TError>(TError domainError, string field, params string[] otherFields)
        where TError : notnull;

    /// <summary>A problem with <paramref name="statusCode"/> for a business error: an override of
    /// <see cref="From{TError}(TError)"/>.</summary>
    /// <returns>The result that writes the problem.</returns>
    IResult Create<TError>(TError domainError, int statusCode)
        where TError : notnull;

    /// <summary>As <see cref="Create{TError}(TError, int)"/>, for a rule about <paramref name="field"/> and
    /// <paramref name="otherFields"/>.</summary>
    /// <returns>The result that writes the problem.</returns>
    IResult Create<TError>(TError domainError, int statusCode, string field, params string[] otherFields)
        where TError : notnull;

    /// <summary>A 400 validation problem with the translated error on <paramref name="field"/> and
    /// <paramref name="otherFields"/>, like a data annotation would.</summary>
    /// <returns>The result that writes the validation problem.</returns>
    IResult Validation<TError>(TError domainError, string field, params string[] otherFields)
        where TError : notnull;
}
