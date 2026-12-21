using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.ServiceDefaults;

/// <summary>
/// Adds the security headers of security-config.md to every response (never overwriting a value an endpoint set).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the framework (UseMiddleware or dependency injection).")]
internal sealed class SecurityHeadersMiddleware(
    RequestDelegate next,
    IOptions<ModeratoServiceDefaultsOptions> options,
    IHostEnvironment environment
)
{
    private readonly ServiceDefaultsSecurityHeadersOptions _settings = options.Value.SecurityHeaders;
    private readonly bool _isHstsSent = !environment.IsDevelopment();

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var (httpContext, middleware) = ((HttpContext, SecurityHeadersMiddleware))state;
            middleware.Apply(httpContext);
            return Task.CompletedTask;
        }, (context, this));
        return next(context);
    }

    private void Apply(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.TryAdd("X-Content-Type-Options", "nosniff");
        headers.TryAdd("Content-Security-Policy", IsHtml(context.Response.ContentType)
            ? _settings.HtmlContentSecurityPolicy
            : _settings.ContentSecurityPolicy);
        headers.TryAdd("Permissions-Policy", _settings.PermissionsPolicy);
        headers.TryAdd("Referrer-Policy", _settings.ReferrerPolicy);
        if (_isHstsSent && context.Request.IsHttps)
            headers.TryAdd(
                "Strict-Transport-Security",
                $"max-age={(long)_settings.HstsMaxAge.TotalSeconds}; includeSubDomains");
    }

    private static bool IsHtml(string? contentType) =>
        contentType is not null && contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase);
}
