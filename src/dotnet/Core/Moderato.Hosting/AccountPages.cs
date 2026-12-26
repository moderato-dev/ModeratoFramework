using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.MultiTenancy;

namespace Moderato.Hosting;

// The sign-in bundle (ADR-0069): dist/account, built by moderatoAccount() of @moderato-dev/account/vite.
internal sealed class AccountPages
{
    private static readonly string[] Paths =
    [
        "/account",
        "/account/connect-refused",
        "/account/forgot-password",
        "/account/reset-password",
        "/account/confirm-email",
        "/account/accept-invitation",
        "/sign-in-refused",
    ];

    private readonly string _page;
    private readonly string _policy;

    private AccountPages(string page, string policy)
    {
        _page = page;
        _policy = policy;
    }

    public static AccountPages? Of(string frontendFolder)
    {
        var folder = Path.Combine(frontendFolder, "account");
        var page = Path.Combine(folder, "index.html");
        return File.Exists(page) ? new AccountPages(page, PolicyOf(Path.Combine(folder, "script-hashes.json"))) : null;
    }

    public void Map(IEndpointRouteBuilder endpoints)
    {
        foreach (var path in Paths)
        {
            endpoints.MapGet(path, (HttpContext context) =>
            {
                Protect(context.Response);
                return TypedResults.PhysicalFile(_page, "text/html; charset=utf-8");
            }).AllowAnonymous().SkipTenantResolution().DisableRateLimiting().ExcludeFromDescription();
        }
    }

    public void Protect(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store";
        response.Headers.ContentSecurityPolicy = _policy;
        response.Headers.XFrameOptions = "DENY";
        response.Headers["Referrer-Policy"] = "no-referrer";
    }

    // Only the scripts of the build; a changed or added one does not run.
    private static string PolicyOf(string hashesFile)
    {
        var hashes = JsonSerializer.Deserialize<string[]>(File.ReadAllText(hashesFile)) ?? [];
        return "default-src 'none'; "
            + $"script-src {string.Join(' ', hashes.Select(hash => $"'{hash}'"))}; "
            + "style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; "
            + "form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
    }
}
