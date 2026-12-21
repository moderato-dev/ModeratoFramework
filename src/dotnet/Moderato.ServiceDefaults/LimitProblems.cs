using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.ServiceDefaults;

/// <summary>
/// The body of a limit's answer (413, 429, 504): Problem Details through the host's
/// <see cref="IProblemDetailsService"/>, so its customizations (<c>traceId</c>, Moderato.AspNetCore.ProblemDetails)
/// apply. These answers are written outside the status code pages of the host (the defaults run first), so they need
/// their own body. Without the service (no <c>AddProblemDetails</c>) the answer stays bodiless.
/// </summary>
internal static class LimitProblems
{
    public static async ValueTask WriteAsync(HttpContext context, int status)
    {
        context.Response.StatusCode = status;
        if (context.Response.HasStarted
            || context.RequestServices.GetService<IProblemDetailsService>() is not { } problems)
            return;

        await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = status, Title = ReasonPhrases.GetReasonPhrase(status) },
        }).ConfigureAwait(false);
    }
}
