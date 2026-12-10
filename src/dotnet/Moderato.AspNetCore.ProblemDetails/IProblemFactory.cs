using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>
/// Turns a business error into Problem Details (RFC 9457), the only wire shape of an error: the translated <c>detail</c>
/// plus the extensions <c>code</c>, <c>messageKey</c>, <c>parameters</c> and, when written, <c>traceId</c>.
/// Use it in the exhaustive switch of an endpoint: <c>MaxAccountsReachedError e =&gt; problems.Create(e, 422)</c>.
/// </summary>
public interface IProblemFactory
{
    /// <summary>A problem with <paramref name="statusCode"/> for a business error (404, 409, 422, ...).</summary>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them (read through <c>DomainError.From</c>).</typeparam>
    /// <param name="domainError">The error.</param>
    /// <param name="statusCode">A client or server error status, 400 to 599.</param>
    /// <returns>The result that writes the problem.</returns>
    IResult Create<TError>(TError domainError, int statusCode)
        where TError : notnull;

    /// <summary>A 400 validation problem with the translated error on <paramref name="field"/>, like a data annotation would.</summary>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them.</typeparam>
    /// <param name="domainError">The error, e.g. an invalid value object.</param>
    /// <param name="field">The request property, as data annotations name it: <c>nameof(OpenAccountRequest.Name)</c>.</param>
    /// <returns>The result that writes the validation problem.</returns>
    IResult Validation<TError>(TError domainError, string field)
        where TError : notnull;
}
