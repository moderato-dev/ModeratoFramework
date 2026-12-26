using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Localization;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

internal static class TenantPages
{
    public const string ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";

    public static async Task<bool> IsSuspendedAsync(HttpContext context, ClaimsPrincipal? user)
    {
        var services = context.RequestServices;
        var claimType = services.GetRequiredService<IOptions<TenantResolutionOptions>>().Value.ClaimType;
        return services.GetService<ITenantCatalog>() is { } catalog
            && TenantId.TryParse(user?.FindFirst(claimType)?.Value, null, out var tenantId)
            && await catalog.FindAsync(tenantId, context.RequestAborted) is { IsSuspended: true };
    }

    public static string RenderSuspended(HttpContext context) => Render(
        context,
        TenancyProblemCodes.TenantSuspended,
        "This organisation is suspended.",
        "Nobody can sign in for now. The data is kept.");

    public static string RenderNoAccess(HttpContext context) => Render(
        context,
        TenancyProblemCodes.TenantNoAccess,
        "You have no access to this organisation.",
        "You are signed in, but not as a user of this organisation.");

    private static string Render(HttpContext context, string key, string titleFallback, string helpFallback)
    {
        var html = HtmlEncoder.Default;
        var title = html.Encode(Text(context, key, titleFallback));
        var help = html.Encode(Text(context, $"{key}-help", helpFallback));
        var retry = html.Encode(Text(context, $"{key}-retry", "Try again"));
        return $"""
            <!doctype html>
            <html lang="{html.Encode(CultureInfo.CurrentUICulture.Name)}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{title}</title>
            </head>
            <body>
            <main>
            <h1>{title}</h1>
            <p>{help}</p>
            <p><a href="{html.Encode($"{context.Request.PathBase}{BffDefaults.LoginPath}")}">{retry}</a></p>
            </main>
            </body>
            </html>
            """;
    }

    private static string Text(HttpContext context, string key, string fallback) =>
        context.RequestServices.GetService<JsonStringLocalizerFactory>()?.Create(
            typeof(TenancyProblemCodes))[key] is { ResourceNotFound: false } text
            ? text.Value
            : fallback;
}
