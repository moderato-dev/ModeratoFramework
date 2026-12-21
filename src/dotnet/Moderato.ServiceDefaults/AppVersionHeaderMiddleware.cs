using Microsoft.AspNetCore.Http;

namespace Moderato.ServiceDefaults;

/// <summary>
/// Adds <see cref="ModeratoAppVersion.HeaderName"/> to every response (never overwriting a value an endpoint set).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the framework (UseMiddleware).")]
internal sealed class AppVersionHeaderMiddleware(
    RequestDelegate next,
    string version
)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var (httpContext, value) = ((HttpContext, string))state;
            httpContext.Response.Headers.TryAdd(ModeratoAppVersion.HeaderName, value);
            return Task.CompletedTask;
        }, (context, version));
        return next(context);
    }
}
