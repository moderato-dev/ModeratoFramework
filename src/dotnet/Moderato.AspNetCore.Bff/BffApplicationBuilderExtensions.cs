using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

/// <summary>The BFF's anti-forgery rule in the pipeline.</summary>
public static class BffApplicationBuilderExtensions
{
    /// <summary>Answers 400 to a request with the session cookie but without <c>X-CSRF: 1</c> on endpoints with
    /// <see cref="BffEndpointConventionBuilderExtensions.RequireBffCsrfHeader{TBuilder}"/>. Call it after
    /// <c>UseAuthentication()</c>, before <c>UseAuthorization()</c> and <c>UseModeratoIdempotency()</c>.</summary>
    /// <param name="app">The app.</param>
    public static IApplicationBuilder UseModeratoBff(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // Read at the first request: resolving the cookie options now would validate the BFF options, which the
        // build-time OpenAPI run skips.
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
