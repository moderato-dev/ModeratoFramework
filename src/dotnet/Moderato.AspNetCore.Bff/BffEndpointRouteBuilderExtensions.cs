using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;

namespace Moderato.AspNetCore.Bff;

/// <summary>Maps <c>/bff/login</c>, <c>/bff/logout</c>, <c>/bff/user</c> and <c>/bff/schemes</c>.</summary>
public static class BffEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the BFF endpoints under <c>/bff</c>: anonymous, without tenant resolution (a user of an unknown tenant can still
    /// see who they are and sign out), excluded from the OpenAPI document (navigations, not API).
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>The <c>/bff</c> group, e.g. for a rate limiter on login.</returns>
    public static RouteGroupBuilder MapModeratoBff(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var group = app.MapGroup("/bff").AllowAnonymous().SkipTenantResolution().ExcludeFromDescription();
        group.MapGet("/login", Login);
        group.MapGet("/logout", Logout);
        group.MapGet("/user", User).RequireBffCsrfHeader();
        group.MapGet("/schemes", Schemes).RequireBffCsrfHeader();
        return group;
    }

    private static async Task<IResult> Login(HttpContext context, IOptions<BffOptions> bff, string? returnUrl, string? scheme)
    {
        var target = LocalPath(returnUrl);
        var signInSchemes = SignInSchemes(bff.Value).ToList();
        var signInScheme = scheme ?? signInSchemes.FirstOrDefault() ?? BffDefaults.OpenIdConnectScheme;
        if (!signInSchemes.Contains(signInScheme, StringComparer.Ordinal))
            return Problems.Create(StatusCodes.Status400BadRequest, BffProblemCodes.UnknownSignInScheme, "The scheme is not one of the sign-in schemes of /bff/schemes.");
        if (IsSignedIn(context.User))
            return TypedResults.LocalRedirect(target);

        // A scheme that authenticates the request itself (Negotiate: the browser's answer to the challenge) signs in here, once.
        if (signInScheme != BffDefaults.OpenIdConnectScheme && await context.AuthenticateAsync(signInScheme) is { Succeeded: true } result)
        {
            await context.SignInAsync(BffDefaults.CookieScheme, result.Principal, result.Properties);
            return TypedResults.LocalRedirect(target);
        }

        return TypedResults.Challenge(new AuthenticationProperties { RedirectUri = target }, [signInScheme]);
    }

    private static async Task<IResult> Schemes(HttpContext context, IOptions<BffOptions> bff, IAuthenticationSchemeProvider schemes)
    {
        context.Response.Headers.CacheControl = "no-store";
        var list = new List<BffSignInScheme>();
        foreach (var name in SignInSchemes(bff.Value))
        {
            if (await schemes.GetSchemeAsync(name) is { } registered)
                list.Add(new BffSignInScheme(name, registered.DisplayName ?? name));
        }

        return TypedResults.Ok(new BffSchemesResponse(list));
    }

    private static IEnumerable<string> SignInSchemes(BffOptions bff) =>
        (bff.HasOpenIdConnect ? bff.AdditionalSignInSchemes.Prepend(BffDefaults.OpenIdConnectScheme) : bff.AdditionalSignInSchemes).Distinct(StringComparer.Ordinal);

    private static async Task<IResult> Logout(HttpContext context, IAuthenticationSchemeProvider schemes, string? sid, string? returnUrl)
    {
        var target = LocalPath(returnUrl);
        if (!IsSignedIn(context.User)) return TypedResults.LocalRedirect(target);

        var sessionId = context.User.FindFirst(BffDefaults.SessionIdClaimType)?.Value;
        if (sessionId is null || sid is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sessionId), Encoding.UTF8.GetBytes(sid)))
            return Problems.Create(StatusCodes.Status400BadRequest, BffProblemCodes.LogoutSessionMismatch,
                "Logout needs the session id of the logoutUrl that /bff/user returns.");

        // Cookie first, then the current login's scheme when it can sign out (OIDC: RP-initiated logout, id_token_hint); back to target.
        var signInScheme = context.User.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value ?? BffDefaults.OpenIdConnectScheme;
        var canSignOut = await schemes.GetSchemeAsync(signInScheme) is { } scheme && typeof(IAuthenticationSignOutHandler).IsAssignableFrom(scheme.HandlerType);
        return TypedResults.SignOut(new AuthenticationProperties { RedirectUri = target },
            canSignOut ? [BffDefaults.CookieScheme, signInScheme] : [BffDefaults.CookieScheme]);
    }

    private static IResult User(HttpContext context, IOptions<TenantResolutionOptions> tenancy, IOptions<PermissionOptions> permissions)
    {
        context.Response.Headers.CacheControl = "no-store";
        var user = context.User;
        if (!IsSignedIn(user)) return TypedResults.Unauthorized();

        var sub = user.FindFirst(BffClaims.Subject)?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var sessionId = user.FindFirst(BffDefaults.SessionIdClaimType)?.Value ?? "";
        return TypedResults.Ok(new BffUserResponse(
            sub,
            user.Identity?.Name ?? sub,
            user.FindFirst(BffClaims.Email)?.Value,
            user.FindFirst(tenancy.Value.ClaimType)?.Value,
            [.. user.FindAll(permissions.Value.ClaimType).Select(claim => claim.Value).Order(StringComparer.Ordinal)],
            new Uri($"{context.Request.PathBase}{BffDefaults.LogoutPath}?sid={Uri.EscapeDataString(sessionId)}", UriKind.Relative)));
    }

    private static bool IsSignedIn(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    /// <summary>A local path (<c>/x</c>, not <c>//host</c> or <c>/\host</c>, no control characters), else <c>/</c>: no open redirect.</summary>
    private static string LocalPath(string? url) =>
        url is { Length: > 0 } && url[0] == '/' && (url.Length == 1 || (url[1] != '/' && url[1] != '\\')) && !url.Any(char.IsControl)
            ? url
            : "/";
}
