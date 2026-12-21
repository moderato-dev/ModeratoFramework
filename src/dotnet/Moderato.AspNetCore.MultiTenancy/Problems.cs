using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>
/// RFC 9457 problems through ASP.NET Core's own <see cref="TypedResults"/>: written by the registered
/// <c>IProblemDetailsService</c>, so the ProblemDetails package's customization applies.
/// </summary>
internal static class Problems
{
    public static IResult Create(int status, string code, string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
