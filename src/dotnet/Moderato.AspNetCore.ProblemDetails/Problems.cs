using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>
/// The <see cref="IProblemFactory"/> problems as results that resolve the factory when written, so an endpoint needs no
/// factory parameter: the error override of <c>ToOk</c>, <c>ToCreated</c>, <c>ToNoContent</c>, <c>ToResult</c>.
/// </summary>
public static class Problems
{
    /// <summary>The problem whose status follows the error kind, as
    /// <see cref="IProblemFactory.From{TError}(TError)"/>.</summary>
    /// <typeparam name="TError">A <c>DomainError</c> or a <c>union</c> of them.</typeparam>
    /// <param name="domainError">The error.</param>
    /// <returns>The result that writes the problem.</returns>
    public static IResult From<TError>(TError domainError)
        where TError : notnull =>
        new FactoryProblem(problems => problems.From(domainError));

    /// <summary>The same for a rule about <paramref name="field"/>:
    /// <c>Problems.From(e, nameof(CreateRoleRequest.Name))</c>.</summary>
    /// <returns>The result that writes the problem.</returns>
    public static IResult From<TError>(TError domainError, string field, params string[] otherFields)
        where TError : notnull =>
        new FactoryProblem(problems => problems.From(domainError, field, otherFields));

    /// <summary>A problem with <paramref name="statusCode"/>, as
    /// <see cref="IProblemFactory.Create{TError}(TError, int)"/>.</summary>
    /// <returns>The result that writes the problem.</returns>
    public static IResult Create<TError>(TError domainError, int statusCode)
        where TError : notnull =>
        new FactoryProblem(problems => problems.Create(domainError, statusCode));

    /// <summary>The same for a rule about <paramref name="field"/>.</summary>
    /// <returns>The result that writes the problem.</returns>
    public static IResult Create<TError>(
        TError domainError,
        int statusCode,
        string field,
        params string[] otherFields)
        where TError : notnull =>
        new FactoryProblem(problems => problems.Create(domainError, statusCode, field, otherFields));

    /// <summary>A 400 validation problem on <paramref name="field"/> and <paramref name="otherFields"/>, as
    /// <see cref="IProblemFactory.Validation{TError}"/>.</summary>
    /// <returns>The result that writes the validation problem.</returns>
    public static IResult Validation<TError>(TError domainError, string field, params string[] otherFields)
        where TError : notnull =>
        new FactoryProblem(problems => problems.Validation(domainError, field, otherFields));

    private sealed class FactoryProblem(
        Func<IProblemFactory, IResult> create
    ) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            ArgumentNullException.ThrowIfNull(httpContext);
            return create(httpContext.RequestServices.GetRequiredService<IProblemFactory>()).ExecuteAsync(httpContext);
        }
    }
}
