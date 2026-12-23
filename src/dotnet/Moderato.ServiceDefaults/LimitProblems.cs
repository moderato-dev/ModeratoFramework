using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.ServiceDefaults;

// Written outside the host's status code pages (the defaults run first): a limit's answer needs its own body.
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
