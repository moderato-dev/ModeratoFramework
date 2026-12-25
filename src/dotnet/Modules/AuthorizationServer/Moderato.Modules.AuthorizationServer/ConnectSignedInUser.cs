using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// The user's browser at /connect/authorize: the app's own sign-in decides who connects.
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class ConnectSignedInUser(
    IOpenIddictApplicationManager applications,
    ConnectedUsers users,
    McpClientAccess access,
    TimeProvider time
) : IOpenIddictServerHandler<OpenIddictServerEvents.HandleAuthorizationRequestContext>
{
    public const string ConnectedAtClaimType = "moderato_connected_at";

    public async ValueTask HandleAsync(OpenIddictServerEvents.HandleAuthorizationRequestContext context)
    {
        var http = context.Transaction.GetHttpRequest()!.HttpContext;
        var session = await http.AuthenticateAsync(BffDefaults.CookieScheme);
        if (session.Principal is not { } signedIn)
        {
            // The metadata names one address for every tenant; the session belongs to a tenant.
            if (await SessionTenants.UrlInOpenTenantAsync(http, LocalUrlOf(http.Request)) is { } url)
            {
                http.Response.Headers.CacheControl = "no-store";
                http.Response.Redirect($"{http.Request.PathBase.ToUriComponent()}{url}");
                context.HandleRequest();
                return;
            }

            if (context.Request.HasPromptValue(PromptValues.None))
            {
                context.Reject(Errors.LoginRequired, "The user is not signed in.");
                return;
            }

            await SignInFirstAsync(http);
            context.HandleRequest();
            return;
        }

        var clientId = context.Request.ClientId!;
        var ct = http.RequestAborted;
        var application = await applications.FindByClientIdAsync(clientId, ct);
        if (application is not null
            && McpClient.In(clientId, await applications.GetPropertiesAsync(application, ct)) is { } mcp
            && !access.IsAllowed(mcp, signedIn.FindFirst(users.TenantClaimType)?.Value))
        {
            context.Reject(Errors.AccessDenied, "The app or the tenant does not allow this client.");
            return;
        }

        // The app has no consent step yet (#257): only a client registered with implicit consent connects.
        if (application is null
            || !await applications.HasConsentTypeAsync(application, ConsentTypes.Implicit, http.RequestAborted))
        {
            context.Reject(Errors.ConsentRequired, "The app cannot ask the user's consent for this client yet.");
            return;
        }

        if (await users.FindAsync(signedIn, http.RequestAborted) is not { } user)
        {
            context.Reject(Errors.AccessDenied, "The user cannot connect a client: blocked, or in no tenant.");
            return;
        }

        context.SignIn(PrincipalOf(context.Request, user.User, signedIn));
    }

    private ClaimsPrincipal PrincipalOf(OpenIddictRequest request, AppUser user, ClaimsPrincipal session)
    {
        var identity = new ClaimsIdentity(AuthorizationServerDefaults.AccessTokenScheme, Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, user.Id.ToString());
        identity.SetClaim(Claims.Name, user.DisplayName);
        identity.SetClaim(users.TenantClaimType, session.FindFirst(users.TenantClaimType)?.Value);
        identity.SetClaim(
            ConnectedUsers.SchemeClaimType,
            session.FindFirst(ConnectedUsers.SchemeClaimType)?.Value);
        identity.SetClaim(
            ConnectedAtClaimType,
            time.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        identity.SetScopes(request.GetScopes());
        identity.SetResources(request.GetResources());
        // Without a destination a claim stays in the refresh token.
        identity.SetDestinations(claim => claim.Type == ConnectedAtClaimType ? [] : [Destinations.AccessToken]);
        return new ClaimsPrincipal(identity);
    }

    private static string LocalUrlOf(HttpRequest request) =>
        $"{request.Path.ToUriComponent()}{request.QueryString.ToUriComponent()}";

    private static async Task SignInFirstAsync(HttpContext http)
    {
        var request = http.Request;
        var here = LocalUrlOf(request);
        var pathBase = request.PathBase.ToUriComponent();
        http.Response.Headers.CacheControl = "no-store";
        // The session cookie is SameSite=Strict: a browser that comes from another site leaves it out. Loading the page
        // once more, now from this site, sends it.
        if (request.Headers["Sec-Fetch-Site"] == "cross-site")
        {
            var url = HtmlEncoder.Default.Encode($"{pathBase}{here}");
            http.Response.Headers.ContentSecurityPolicy =
                "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";
            http.Response.ContentType = "text/html; charset=utf-8";
            await http.Response.WriteAsync(
                $"""
                <!doctype html>
                <html lang="en">
                <head><meta charset="utf-8"><meta http-equiv="refresh" content="0;url={url}"><title>Sign in</title></head>
                <body><a href="{url}">Continue</a></body>
                </html>
                """,
                http.RequestAborted);
            return;
        }

        http.Response.Redirect($"{pathBase}{BffDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(here)}");
    }
}
