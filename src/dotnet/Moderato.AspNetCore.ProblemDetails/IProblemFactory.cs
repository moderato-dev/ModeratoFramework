using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>
/// Turns a business error into Problem Details (RFC 9457), the only wire shape of an error: the translated
/// <c>detail</c>
/// plus the extensions <c>code</c>, <c>messageKey</c>, <c>parameters</c> and, when written, <c>traceId</c>.
/// Map by kind with <c>error =&gt; problems.From(error)</c>; override single errors in a switch, e.g. to name the
/// field: <c>AccountErrors.InvalidName e =&gt; problems.Validation(e, nameof(OpenAccountRequest.Name)), _ =&gt;
/// problems.From(error)</c>.
/// </summary>
public interface IProblemFactory
{
    /// <summary>
    /// A problem whose status follows the error kind: <c>NotFoundError</c> 404, <c>InvalidReferenceError</c> 422,
    /// <c>StateConflictError</c> 409, <c>RuleViolationError</c> 422, <c>InvalidError</c> 400, <c>ConcurrencyError</c>
    /// 409 (<c>StaleVersionError</c> 412: only <c>If-Match</c> causes it).
    /// </summary>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them (read through
    /// <c>DomainError.From</c>).</typeparam>
    /// <param name="domainError">The error.</param>
    /// <returns>The result that writes the problem.</returns>
    /// <exception cref="ArgumentException">The error derives from no error kind (MOD0107), or is not a domain
    /// error.</exception>
    IResult From<TError>(TError domainError)
        where TError : notnull;

    /// <summary>
    /// A problem with <paramref name="statusCode"/> for a business error: an override of <see cref="From{TError}"/>.
    /// </summary>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them (read through
    /// <c>DomainError.From</c>).</typeparam>
    /// <param name="domainError">The error.</param>
    /// <param name="statusCode">A client or server error status, 400 to 599.</param>
    /// <returns>The result that writes the problem.</returns>
    IResult Create<TError>(TError domainError, int statusCode)
        where TError : notnull;

    /// <summary>
    /// A 400 validation problem with the translated error on <paramref name="field"/>, like a data annotation would.
    /// </summary>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them.</typeparam>
    /// <param name="domainError">The error, e.g. an invalid value object.</param>
    /// <param name="field">The request property, as data annotations name it:
    /// <c>nameof(OpenAccountRequest.Name)</c>.</param>
    /// <returns>The result that writes the validation problem.</returns>
    IResult Validation<TError>(TError domainError, string field)
        where TError : notnull;
}
