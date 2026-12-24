using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Moderato.AspNetCore.Idempotency;

internal static class Problems
{
    public static string TypeOf(string code) => HelpLinks.For("Moderato.AspNetCore.Idempotency", code);

    public static Task WriteAsync(HttpContext context, int status, string code, string detail)
    {
        var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Status = status,
            Type = TypeOf(code),
            Detail = detail,
            Extensions = { ["code"] = code },
        };
        // On start: the app's CustomizeProblemDetails may give the problem the type of its own error documentation.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.Link = StringValues.Concat(
                context.Response.Headers.Link,
                $"<{problem.Type}>; rel=\"describedby\"");
            return Task.CompletedTask;
        });
        return TypedResults.Problem(problem).ExecuteAsync(context);
    }
}
