using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// The page of the web app's sign-in bundle (ADR-0069) and the ways to sign in it offers.
internal static class SignInPage
{
    public static string UrlOf(HttpRequest request, string returnUrl, TenantId? tenant) =>
        UrlOf(request, BffDefaults.SignInPagePath, returnUrl, tenant);

    // Without the path base of the request, for SessionTenants.UrlInTenantAsync.
    public static string PathOf(string returnUrl, TenantId? tenant) =>
        $"{BffDefaults.SignInPagePath}?{Query(returnUrl, tenant)}";

    public static string UrlOf(HttpRequest request, string page, string returnUrl, TenantId? tenant) =>
        $"{request.PathBase}{page}?{Query(returnUrl, tenant)}";

    public static string LoginUrlOf(HttpRequest request, string? scheme, string returnUrl, TenantId? tenant) =>
        $"{request.PathBase}{BffDefaults.LoginPath}?"
        + (scheme is null ? "" : $"scheme={Uri.EscapeDataString(scheme)}&")
        + Query(returnUrl, tenant);

    // A choice for the user, or a form to fill in. One provider only: straight there.
    public static bool IsNeeded(IReadOnlyCollection<AuthenticationScheme> offered) =>
        offered.Count > 1 || offered.Any(scheme => scheme.Name == BffDefaults.LocalScheme);

    // As ASP.NET Core Identity does: a scheme without a display name (persona) is not offered.
    public static async Task<IReadOnlyList<AuthenticationScheme>> OfferedAsync(
        BffOptions bff,
        IAuthenticationSchemeProvider schemes)
    {
        var offered = new List<AuthenticationScheme>();
        foreach (var name in NamesOf(bff))
        {
            if (await schemes.GetSchemeAsync(name) is { DisplayName.Length: > 0 } scheme)
                offered.Add(scheme);
        }

        return offered;
    }

    public static IEnumerable<string> NamesOf(BffOptions bff) =>
        (bff.HasOpenIdConnect
            ? bff.AdditionalSignInSchemes.Prepend(BffDefaults.OpenIdConnectScheme)
            : bff.AdditionalSignInSchemes).Distinct(StringComparer.Ordinal);

    // No open redirect: //host, /\host and control characters are refused.
    public static string LocalPath(string? url) =>
        url is { Length: > 0 } && url[0] == '/' && (url.Length == 1 || (url[1] != '/' && url[1] != '\\')) && !url.Any(
            char.IsControl)
            ? url
            : "/";

    private static string Query(string returnUrl, TenantId? tenant) =>
        $"returnUrl={Uri.EscapeDataString(returnUrl)}"
        + (tenant is { } id ? string.Create(CultureInfo.InvariantCulture, $"&tenant={id}") : "");
}
