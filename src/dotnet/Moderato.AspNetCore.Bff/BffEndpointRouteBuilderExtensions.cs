using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// Maps <c>/bff/login</c>, <c>/bff/logout</c>, <c>/bff/user</c>, <c>/bff/schemes</c>, <c>/bff/signed-in</c> and, with
/// the local scheme, <c>/bff/login/local</c>.
/// </summary>
public static class BffEndpointRouteBuilderExtensions
{
    /// <summary>Maps the BFF endpoints under <c>/bff</c>: anonymous, without tenant resolution (a user of an unknown
    /// tenant can still see who they are and sign out), excluded from the OpenAPI document (navigations, not
    /// API).</summary>
    /// <param name="app">The app.</param>
    /// <returns>The <c>/bff</c> group, e.g. for a rate limiter on login.</returns>
    public static RouteGroupBuilder MapModeratoBff(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var group = app.MapGroup("/bff").AllowAnonymous().SkipTenantResolution().ExcludeFromDescription();
        group.MapGet("/login", Login);
        group.MapGet("/logout", Logout);
        group.MapGet("/signed-in", SignedIn);
        group.MapGet("/tenant-suspended", TenantSuspended);
        group.MapGet("/user", User).RequireBffCsrfHeader();
        group.MapGet("/schemes", Schemes).RequireBffCsrfHeader();
        if (app.ServiceProvider.GetRequiredService<IServiceProviderIsService>().IsService(typeof(LocalSignIn)))
        {
            group.MapGet("/login/local", LocalSignInForm);
            group.MapPost("/login/local", LocalSignInPost);
        }

        return group;
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult SignedIn(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ContentSecurityPolicy = Bff.SignedInPage.ContentSecurityPolicy;
        return TypedResults.Content(Bff.SignedInPage.Html, "text/html; charset=utf-8");
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult TenantSuspended(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ContentSecurityPolicy = SuspendedTenant.ContentSecurityPolicy;
        return TypedResults.Content(SuspendedTenant.Render(context), "text/html; charset=utf-8");
    }

    private static async Task<IResult> SignInUnlessSuspendedAsync(
        HttpContext context,
        ClaimsPrincipal session,
        string target)
    {
        if (await SuspendedTenant.IsTenantOfAsync(context, session))
            return TypedResults.LocalRedirect($"{context.Request.PathBase}{BffDefaults.TenantSuspendedPath}");

        await context.SignInAsync(BffDefaults.CookieScheme, session, new AuthenticationProperties());
        return TypedResults.LocalRedirect(target);
    }

    private static async Task<IResult> Login(
        HttpContext context,
        IOptions<BffOptions> bff,
        IOptions<PermissionOptions> permissions,
        ILoggerFactory logger,
        string? returnUrl,
        string? scheme)
    {
        var target = LocalPath(returnUrl);
        var signInSchemes = SignInSchemes(bff.Value).ToList();
        var signInScheme = scheme ?? signInSchemes.FirstOrDefault() ?? BffDefaults.OpenIdConnectScheme;
        if (!signInSchemes.Contains(signInScheme, StringComparer.Ordinal))
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.UnknownSignInScheme,
                "The scheme is not one of the sign-in schemes of /bff/schemes.");

        if (IsSignedIn(context.User))
            return TypedResults.LocalRedirect(target);

        // Windows authenticates the request itself: sign only the mapped user into the session cookie, once, never the
        // raw Windows principal.
        if (signInScheme == BffDefaults.WindowsScheme && await context.AuthenticateAsync(
            signInScheme) is { Succeeded: true } result)
        {
            if (BffClaims.ToWindowsSessionPrincipal(
                result.Principal,
                signInScheme,
                bff.Value,
                permissions.Value.ClaimType) is not { } session)
            {
                BffLog.WindowsUserWithoutSid(
                    logger.CreateLogger(typeof(BffEndpointRouteBuilderExtensions)),
                    result.Principal.Identity?.AuthenticationType);
                return Problems.Create(
                    StatusCodes.Status403Forbidden,
                    BffProblemCodes.SignInFailed,
                    "The Windows user has no SID, the session's subject.");
            }

            return await SignInUnlessSuspendedAsync(context, session, target);
        }

        return TypedResults.Challenge(new AuthenticationProperties { RedirectUri = target }, [signInScheme]);
    }

    private static IResult LocalSignInForm(
        HttpContext context,
        IAntiforgery antiforgery,
        string? returnUrl,
        string? error)
    {
        var target = LocalPath(returnUrl);
        if (IsSignedIn(context.User))
            return TypedResults.LocalRedirect(target);

        var tokens = antiforgery.GetAndStoreTokens(context);
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; form-action 'self'; frame-ancestors "
            + "'none'; base-uri 'none'";
        return TypedResults.Content(
            Bff.LocalSignInForm.Render(
                $"{context.Request.PathBase}{BffDefaults.LocalSignInPath}",
                tokens.FormFieldName,
                tokens.RequestToken!,
                target,
                error is not null),
            "text/html; charset=utf-8");
    }

    // Antiforgery first: another site's post uses up no attempt (login CSRF). One message for every failure (no account
    // enumeration); the log never holds the user name or password.
    private static async Task<IResult> LocalSignInPost(
        HttpContext context,
        IAntiforgery antiforgery,
        LocalSignIn localSignIn,
        LocalSignInRateLimiter rateLimiter,
        IOptions<BffOptions> bff,
        IOptions<PermissionOptions> permissions,
        ILoggerFactory logger)
    {
        if (!context.Request.HasFormContentType || !await antiforgery.IsRequestValidAsync(context))
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.SignInFormInvalid,
                "The sign-in post needs the antiforgery token of the sign-in form.");

        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var userName = form[Bff.LocalSignInForm.UserNameField].ToString();
        var log = logger.CreateLogger(typeof(BffEndpointRouteBuilderExtensions));
        if (!rateLimiter.TryAcquire(
            context.Connection.RemoteIpAddress,
            localSignIn.NormalizeUserName(userName),
            out var retryAfter))
        {
            BffLog.LocalSignInFailed(log, "rate-limited");
            context.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(
                CultureInfo.InvariantCulture);
            return Problems.Create(
                StatusCodes.Status429TooManyRequests,
                BffProblemCodes.SignInRateLimited,
                "Too many sign-in attempts. Wait a moment and try again.");
        }

        var target = LocalPath(form[Bff.LocalSignInForm.ReturnUrlField]);
        var outcome = await localSignIn.CheckPasswordAsync(
            userName,
            form[Bff.LocalSignInForm.PasswordField].ToString());
        if (outcome.Account is not { } account)
        {
            BffLog.LocalSignInFailed(log, outcome.FailureReason ?? "unknown");
            return TypedResults.LocalRedirect(
                $"{context.Request.PathBase}{BffDefaults.LocalSignInPath}?error={Bff.LocalSignInForm.FailedError}"
                + $"&returnUrl={Uri.EscapeDataString(target)}");
        }

        return await SignInUnlessSuspendedAsync(
            context,
            BffClaims.ToLocalSessionPrincipal(account, BffDefaults.LocalScheme, bff.Value, permissions.Value.ClaimType),
            target);
    }

    private static async Task<IResult> Schemes(
        HttpContext context,
        IOptions<BffOptions> bff,
        IAuthenticationSchemeProvider schemes)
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
        (bff.HasOpenIdConnect
            ? bff.AdditionalSignInSchemes.Prepend(BffDefaults.OpenIdConnectScheme)
            : bff.AdditionalSignInSchemes).Distinct(StringComparer.Ordinal);

    private static async Task<IResult> Logout(
        HttpContext context,
        IAuthenticationSchemeProvider schemes,
        string? sid,
        string? returnUrl)
    {
        var target = LocalPath(returnUrl);
        if (!IsSignedIn(context.User))
            return TypedResults.LocalRedirect(target);

        var sessionId = context.User.FindFirst(BffDefaults.SessionIdClaimType)?.Value;
        if (sessionId is null || sid is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sessionId), Encoding.UTF8.GetBytes(sid)))
            return Problems.Create(StatusCodes.Status400BadRequest, BffProblemCodes.LogoutSessionMismatch,
                "Logout needs the session id of the logoutUrl that /bff/user returns.");

        // Cookie first, then the current login's scheme when it can sign out (OIDC: RP-initiated logout,
        // id_token_hint); back to target.
        var signInScheme = context.User.FindFirst(
            BffDefaults.SignInSchemeClaimType)?.Value ?? BffDefaults.OpenIdConnectScheme;
        var canSignOut = await schemes.GetSchemeAsync(
            signInScheme) is { } scheme && typeof(IAuthenticationSignOutHandler).IsAssignableFrom(
            scheme.HandlerType);
        return TypedResults.SignOut(new AuthenticationProperties { RedirectUri = target },
            canSignOut ? [BffDefaults.CookieScheme, signInScheme] : [BffDefaults.CookieScheme]);
    }

    private static async Task<IResult> User(
        HttpContext context,
        IOptions<TenantResolutionOptions> tenancy,
        IOptions<PermissionOptions> permissions)
    {
        context.Response.Headers.CacheControl = "no-store";
        var user = context.User;
        if (!IsSignedIn(user))
            return TypedResults.Unauthorized();

        var sub = user.FindFirst(BffClaims.Subject)?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var sessionId = user.FindFirst(BffDefaults.SessionIdClaimType)?.Value ?? "";
        var tenantId = user.FindFirst(tenancy.Value.ClaimType)?.Value;
        return TypedResults.Ok(new BffUserResponse(
            sub,
            user.Identity?.Name ?? sub,
            user.FindFirst(BffClaims.Email)?.Value,
            tenantId,
            await TenantSlugOfAsync(context, tenantId),
            [.. user.FindAll(permissions.Value.ClaimType).Select(claim => claim.Value).Order(StringComparer.Ordinal)],
            new Uri(
                $"{context.Request.PathBase}{BffDefaults.LogoutPath}?sid={Uri.EscapeDataString(sessionId)}",
                UriKind.Relative))
        {
            // Another strategy (path, header) may still find a tenant on the API calls.
            IsTenantMissing = tenantId is null
                && context.RequestServices.GetService<ITenantResolver>() is ClaimTenantResolver,
        });
    }

    private static async Task<string?> TenantSlugOfAsync(HttpContext context, string? tenantId) =>
        context.RequestServices.GetService<ITenantCatalog>() is { } catalog
            && TenantId.TryParse(tenantId, null, out var id)
            ? (await catalog.FindAsync(id, context.RequestAborted))?.Slug.Value
            : null;

    private static bool IsSignedIn(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    // No open redirect: //host, /\host and control characters are refused.
    private static string LocalPath(string? url) =>
        url is { Length: > 0 } && url[0] == '/' && (url.Length == 1 || (url[1] != '/' && url[1] != '\\')) && !url.Any(
            char.IsControl)
            ? url
            : "/";
}
