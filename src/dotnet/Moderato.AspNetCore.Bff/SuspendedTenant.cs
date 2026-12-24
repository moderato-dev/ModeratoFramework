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

internal static class SuspendedTenant
{
    public const string ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";

    public static async Task<bool> IsTenantOfAsync(HttpContext context, ClaimsPrincipal? user)
    {
        var services = context.RequestServices;
        var claimType = services.GetRequiredService<IOptions<TenantResolutionOptions>>().Value.ClaimType;
        return services.GetService<ITenantCatalog>() is { } catalog
            && TenantId.TryParse(user?.FindFirst(claimType)?.Value, null, out var tenantId)
            && await catalog.FindAsync(tenantId, context.RequestAborted) is { IsSuspended: true };
    }

    public static string Render(HttpContext context)
    {
        var html = HtmlEncoder.Default;
        var title = html.Encode(Text(context, TenancyProblemCodes.TenantSuspended, "This organisation is suspended."));
        var help = html.Encode(Text(
            context,
            $"{TenancyProblemCodes.TenantSuspended}-help",
            "Nobody can sign in for now. The data is kept."));
        var retry = html.Encode(Text(context, $"{TenancyProblemCodes.TenantSuspended}-retry", "Try again"));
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
