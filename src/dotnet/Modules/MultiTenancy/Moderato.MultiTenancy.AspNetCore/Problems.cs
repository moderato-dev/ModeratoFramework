using Microsoft.AspNetCore.Http;

namespace Moderato.MultiTenancy.AspNetCore;

internal static class Problems
{
    public static IResult Create(int status, string code, string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
