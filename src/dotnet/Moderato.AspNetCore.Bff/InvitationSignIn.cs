using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Bff;

// The token of an invitation on its way to the sign-in that accepts it: never in a URL, so in no log. First a cookie
// of the browser that opened the link, then the encrypted state of the OpenID Connect challenge.
internal static class InvitationSignIn
{
    // The page with the link of the mail; with this query it says that the sign-in could not accept the invitation.
    public const string PagePath = "/account/accept-invitation";
    public const string RefusedPath = PagePath + "?refused=true";

    private const string StateItem = ".moderato.bff.invitation";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public static void Keep(HttpContext context, BffOptions options, string token)
    {
        var cookie = CookieOptions();
        cookie.MaxAge = Lifetime;
        context.Response.Cookies.Append(NameOf(options), token, cookie);
    }

    public static bool IsKept(HttpContext context, BffOptions options) =>
        context.Request.Cookies.ContainsKey(NameOf(options));

    // One sign-in can use it: the next one in this browser starts without.
    public static void MoveTo(AuthenticationProperties state, HttpContext context, BffOptions options)
    {
        if (context.Request.Cookies[NameOf(options)] is not { Length: > 0 } token)
            return;

        state.Items[StateItem] = token;
        context.Response.Cookies.Delete(NameOf(options), CookieOptions());
    }

    public static string? TakeFrom(AuthenticationProperties? state) =>
        state is not null && state.Items.Remove(StateItem, out var token) ? token : null;

    private static string NameOf(BffOptions options) => $"{options.CookieName}-invitation";

    private static CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        IsEssential = true,
    };
}
