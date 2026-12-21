using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// RFC 9457 problems through <see cref="TypedResults"/>: written by the registered <c>IProblemDetailsService</c>.
/// </summary>
internal static class Problems
{
    public static IResult Create(int status, string code, string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
