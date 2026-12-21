using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

/// <summary>The BFF's anti-forgery rule in the pipeline.</summary>
public static class BffApplicationBuilderExtensions
{
    /// <summary>
    /// Rejects requests to endpoints with
    /// <see cref="BffEndpointConventionBuilderExtensions.RequireBffCsrfHeader{TBuilder}"/> that carry the session
    /// cookie without <c>X-CSRF: 1</c> (400 Problem Details). A cross-site page cannot add a custom header without a
    /// CORS preflight, so the header proves a same-origin script. Requests without the cookie (bearer clients, test
    /// sign-ins, webhooks) have no ambient credential to abuse and pass. After <c>UseAuthentication()</c>, before
    /// <c>UseAuthorization()</c> and <c>UseModeratoIdempotency()</c>.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>The same app.</returns>
    public static IApplicationBuilder UseModeratoBff(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // Read at the first request, not while building the pipeline: the build-time OpenAPI run builds it with the
        // start-up validation skipped, and resolving the cookie options would validate the BFF options there. A missing
        // AddModeratoBff() therefore fails at the first cookie request, not at start.
        var services = app.ApplicationServices;
        var cookieName = new Lazy<string>(() => services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(BffDefaults.CookieScheme).Cookie.Name
            ?? throw new InvalidOperationException("The BFF cookie has no name: call builder.AddModeratoBff() first."));

        return app.Use(next => async context =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<BffCsrfHeaderMetadata>() is not null
                && context.Request.Cookies.ContainsKey(cookieName.Value)
                && !string.Equals(
                    context.Request.Headers[BffDefaults.CsrfHeaderName],
                    BffDefaults.CsrfHeaderValue,
                    StringComparison.Ordinal))
            {
                await Problems.Create(
                    StatusCodes.Status400BadRequest,
                    BffProblemCodes.CsrfHeaderRequired,
                    $"Requests with the session cookie need the header {BffDefaults.CsrfHeaderName}: "
                    + $"{BffDefaults.CsrfHeaderValue}.").ExecuteAsync(
                        context);
                return;
            }

            await next(context);
        });
    }
}
