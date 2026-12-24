using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

// "Continue as <user>" once the session is over: who signed in last through a provider that may still know the user
// (single sign-on, Windows). Gone after a sign-out; it signs nobody in.
internal static class RememberedUser
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public static async Task RememberAsync(HttpContext context, ClaimsPrincipal session)
    {
        var bff = context.RequestServices.GetRequiredService<IOptions<BffOptions>>().Value;
        var offered = await SignInPage.OfferedAsync(
            bff,
            context.RequestServices.GetRequiredService<IAuthenticationSchemeProvider>());
        var scheme = session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value;
        if (!SignInPage.IsNeeded(offered)
            || scheme == BffDefaults.LocalScheme
            || offered.All(known => known.Name != scheme)
            || session.FindFirst(BffClaims.Name)?.Value is not { } name)
        {
            Forget(context, bff);
            return;
        }

        context.Response.Cookies.Append(
            CookieName(bff),
            Protector(context).Protect(JsonSerializer.Serialize(new Entry(scheme!, name))),
            Options(Lifetime));
    }

    public static (string Scheme, string Name)? Read(HttpContext context, BffOptions bff)
    {
        if (context.Request.Cookies[CookieName(bff)] is not { Length: > 0 } value)
            return null;

        try
        {
            return JsonSerializer.Deserialize<Entry>(Protector(context).Unprotect(value)) is { } entry
                ? (entry.Scheme, entry.Name)
                : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;
        }
    }

    public static void Forget(HttpContext context, BffOptions bff)
    {
        if (context.Request.Cookies.ContainsKey(CookieName(bff)))
            context.Response.Cookies.Delete(CookieName(bff), Options(maxAge: null));
    }

    private static string CookieName(BffOptions bff) => $"{bff.CookieName}-user";

    private static IDataProtector Protector(HttpContext context) =>
        context.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector(
            "Moderato.Bff.RememberedUser");

    private static CookieOptions Options(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        MaxAge = maxAge,
    };

    private sealed record Entry(string Scheme, string Name);
}
