using Microsoft.AspNetCore.Builder;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>Adds the Problem Details middleware.</summary>
public static class ProblemDetailsApplicationBuilderExtensions
{
    /// <summary>
    /// Exception handler (generic 500 with <c>traceId</c>) and status code pages (bodiless 400, 401, 403, 404, 405,
    /// 415, ... become Problem Details). Call it first, before <c>UseAuthentication</c>/<c>UseAuthorization</c>, so
    /// their answers are covered.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>The same app, for chaining.</returns>
    public static IApplicationBuilder UseModeratoProblemDetails(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseExceptionHandler().UseStatusCodePages();
    }
}
