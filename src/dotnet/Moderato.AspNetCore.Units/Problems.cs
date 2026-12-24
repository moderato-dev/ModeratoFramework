using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Units;

internal static class Problems
{
    public static IResult Create(int status, string code, string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    public static IResult Unknown() => Create(
        StatusCodes.Status404NotFound,
        UnitProblemCodes.UnitUnknown,
        "The unit of this request is not known.");
}
