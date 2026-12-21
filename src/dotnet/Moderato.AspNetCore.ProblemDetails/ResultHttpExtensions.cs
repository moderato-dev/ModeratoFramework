using Microsoft.AspNetCore.Http;
using Moderato.Results;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>
/// A use case's result as the endpoint's answer: success → its typed result, error → Problem Details by kind
/// (<see cref="Problems.From{TError}"/>) or by the <c>error</c> override. Keeps an endpoint one expression.
/// </summary>
public static class ResultHttpExtensions
{
    /// <summary>200 with the value; an error → its problem.</summary>
    /// <typeparam name="T">The value.</typeparam>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them.</typeparam>
    /// <param name="result">The use case's result.</param>
    /// <param name="error">Override per error, e.g. <c>e =&gt; e switch { X x =&gt; Problems.Validation(x, "Name"), _
    /// =&gt; Problems.From(e) }</c>; default by kind.</param>
    /// <returns>The answer.</returns>
    public static Task<IResult> ToOk<T, TError>(
        this Task<Result<T, TError>> result,
        Func<TError, IResult>? error = null)
        where T : notnull
        where TError : notnull =>
        result.ToResult(value => TypedResults.Ok(value), error);

    /// <summary>
    /// 201 with the value and the location of the route named <paramref name="routeName"/>; an error → its problem.
    /// </summary>
    /// <typeparam name="T">The value.</typeparam>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them.</typeparam>
    /// <param name="result">The use case's result.</param>
    /// <param name="routeName">The name of the endpoint that reads the created resource (<c>WithName</c>).</param>
    /// <param name="routeValues">Its route values from the value: <c>ok =&gt; new { accountId = ok.AccountId
    /// }</c>.</param>
    /// <param name="error">Override per error; default by kind.</param>
    /// <returns>The answer.</returns>
    public static Task<IResult> ToCreated<T, TError>(
        this Task<Result<T, TError>> result,
        string routeName,
        Func<T, object> routeValues,
        Func<TError, IResult>? error = null)
        where T : notnull
        where TError : notnull
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(routeName);
        ArgumentNullException.ThrowIfNull(routeValues);
        return result.ToResult(value => TypedResults.CreatedAtRoute(value, routeName, routeValues(value)), error);
    }

    /// <summary>204; an error → its problem.</summary>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them.</typeparam>
    /// <param name="result">The use case's result.</param>
    /// <param name="error">Override per error; default by kind.</param>
    /// <returns>The answer.</returns>
    public static async Task<IResult> ToNoContent<TError>(
        this Task<Result<TError>> result,
        Func<TError, IResult>? error = null)
        where TError : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        return (await result.ConfigureAwait(false)).Match(
            success: () => TypedResults.NoContent(),
            failure: error ?? Problems.From
        );
    }

    /// <summary>
    /// What <paramref name="success"/> makes of the value (e.g. <c>TypedResults.Ok(x).WithETag(...)</c>); an error →
    /// its problem.
    /// </summary>
    /// <typeparam name="T">The value.</typeparam>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them.</typeparam>
    /// <param name="result">The use case's result.</param>
    /// <param name="success">The answer to the value.</param>
    /// <param name="error">Override per error; default by kind.</param>
    /// <returns>The answer.</returns>
    public static async Task<IResult> ToResult<T, TError>(
        this Task<Result<T, TError>> result, Func<T, IResult> success, Func<TError, IResult>? error = null)
        where T : notnull
        where TError : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(success);
        return (await result.ConfigureAwait(false)).Match(
            success: success,
            failure: error ?? Problems.From
        );
    }
}
