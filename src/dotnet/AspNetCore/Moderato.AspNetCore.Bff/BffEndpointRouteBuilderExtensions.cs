using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
/// Maps <c>/bff/login</c>, <c>/bff/logout</c>, <c>/bff/user</c>, <c>/bff/schemes</c>, <c>/bff/signed-in</c>,
/// <c>/bff/sign-in</c> (the steps of the sign-in page), <c>/bff/backchannel-logout</c>,
/// <c>/bff/frontchannel-logout</c> and, with <see cref="IUserSessions"/>, <c>/bff/sessions</c>.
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
        group.MapGet("/tenant-no-access", TenantNoAccess);
        group.MapGet("/user", User).RequireBffCsrfHeader();
        group.MapGet("/schemes", Schemes).RequireBffCsrfHeader();
        var known = app.ServiceProvider.GetRequiredService<IServiceProviderIsService>();
        SignInFlowEndpoints.Map(
            group,
            hasLocalAccounts: known.IsService(typeof(LocalSignIn)),
            hasPasskeys: known.IsService(typeof(IPasskeySignIn)));
        ProviderLogoutEndpoints.Map(group);
        if (known.IsService(typeof(IUserSessions)))
            UserSessionEndpoints.Map(group);
        foreach (var endpoints in app.ServiceProvider.GetServices<IBffEndpoints>())
            endpoints.Map(group);
        return group;
    }

    private static IResult SignedIn(HttpContext context, string? to)
    {
        if (to is not null)
            return TypedResults.LocalRedirect(SignInPage.LocalPath(to));

        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ContentSecurityPolicy = Bff.SignedInPage.ContentSecurityPolicy;
        return TypedResults.Content(Bff.SignedInPage.Html, "text/html; charset=utf-8");
    }

    private static Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult TenantSuspended(HttpContext context) =>
        TenantPage(context, TenantPages.RenderSuspended(context));

    private static Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult TenantNoAccess(HttpContext context) =>
        TenantPage(context, TenantPages.RenderNoAccess(context));

    private static Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult TenantPage(HttpContext context, string html)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ContentSecurityPolicy = TenantPages.ContentSecurityPolicy;
        return TypedResults.Content(html, "text/html; charset=utf-8");
    }

    private static async Task<IResult> Login(
        HttpContext context,
        IOptions<BffOptions> bff,
        IOptions<PermissionOptions> permissions,
        ILoggerFactory logger,
        BffTicketStore store,
        SignInFlowStore flows,
        IAuthenticationSchemeProvider schemes,
        string? returnUrl,
        string? scheme,
        TenantId? tenant)
    {
        var target = SignInPage.LocalPath(returnUrl);
        var signInSchemes = SignInPage.NamesOf(bff.Value).ToList();
        var signInScheme = scheme ?? signInSchemes.FirstOrDefault() ?? BffDefaults.OpenIdConnectScheme;
        if (!signInSchemes.Contains(signInScheme, StringComparer.Ordinal))
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.UnknownSignInScheme,
                "The scheme is not one of the sign-in schemes of /bff/schemes.");

        var named = (await SessionTenants.TenantOfRequestAsync(context, context.RequestAborted))?.Id;
        if (named is not null && tenant is not null && named != tenant)
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                TenancyProblemCodes.TenantConflict,
                "The URL or a header names another tenant than the tenant parameter.");

        var requested = named ?? (SessionTenants.IsMultiTenant(context) ? tenant : null);
        if (ScreenLock.IsUnlock(target) || StepUp.Of(target) is not null)
            requested ??= SessionTenants.IsMultiTenant(context) ? SessionTenants.TenantOf(context, context.User) : null;
        else if (!InvitationSignIn.IsKept(context, bff.Value) && await IsSignedInToAsync(context, store, requested))
            return TypedResults.LocalRedirect(
                await SessionTenants.UrlInTenantAsync(
                    context,
                    requested ?? SessionTenants.TenantOf(context, context.User),
                    target));

        await flows.RemoveAsync(context, context.RequestAborted);   // one left halfway: this is a new sign-in
        if (scheme is null && SignInPage.IsNeeded(await SignInPage.OfferedAsync(bff.Value, schemes)))
            return TypedResults.LocalRedirect(SignInPage.UrlOf(context.Request, target, requested));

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
                return TypedResults.LocalRedirect(
                    await SessionTenants.UrlInTenantAsync(context, requested, BffDefaults.SignInRefusedPath));
            }

            return TypedResults.LocalRedirect(await TenantSignIn.SignInAsync(context, session, requested, target));
        }

        ReturnToTheRegisteredUrl(context);
        var state = SignInState(context, requested, target);
        if (signInScheme == BffDefaults.OpenIdConnectScheme)
            InvitationSignIn.MoveTo(state, context, bff.Value);
        return TypedResults.Challenge(state, [signInScheme]);
    }

    // One redirect URI at the identity provider for every tenant path: /bff/signin-oidc, not /t/acme/bff/signin-oidc.
    internal static void ReturnToTheRegisteredUrl(HttpContext context)
    {
        if (context.Features.Get<TenantPathFeature>() is { } path
            && context.Features.Get<IAuthenticationFeature>() is { } authentication)
            authentication.OriginalPathBase = path.RootPathBase;
    }

    private static async Task<bool> IsSignedInToAsync(HttpContext context, BffTicketStore store, TenantId? requested)
    {
        if (requested is null)
            return IsSignedIn(context.User);

        var session = SessionTenants.NameOf(requested);
        if (IsSignedIn(context.User) && SessionTenants.NameOf(context, context.User) == session)
            return true;

        if (!SessionTenants.IsTenantInSession(context)
            || !await store.HasSessionAsync(context, session, context.RequestAborted))
            return false;

        await store.ChooseAsync(context, session, context.RequestAborted);
        return true;
    }

    internal static AuthenticationProperties SignInState(HttpContext context, TenantId? requested, string target)
    {
        var state = new AuthenticationProperties { RedirectUri = target };
        if (requested is { } tenant)
            state.Items[BffDefaults.RequestedTenantItem] = tenant.ToString();
        if (context.Features.Get<BffBrowserSession>() is { } browser)
        {
            state.Items[BffTicketStore.BrowserItem] = browser.BrowserId;
            state.Items[BffTicketStore.KeyItem] = browser.Key;
        }

        return StepUp.Mark(ScreenLock.Mark(state, target), target);
    }

    private static async Task<IResult> Schemes(
        HttpContext context,
        IOptions<BffOptions> bff,
        IAuthenticationSchemeProvider schemes)
    {
        context.Response.Headers.CacheControl = "no-store";
        var list = new List<BffSignInScheme>();
        foreach (var name in SignInPage.NamesOf(bff.Value))
        {
            if (await schemes.GetSchemeAsync(name) is { } registered)
                list.Add(new BffSignInScheme(name, registered.DisplayName ?? name));
        }

        return TypedResults.Ok(new BffSchemesResponse(list));
    }

    private static async Task<IResult> Logout(
        HttpContext context,
        IAuthenticationSchemeProvider schemes,
        IOptions<BffOptions> bff,
        string? sid,
        string? returnUrl,
        [FromQuery(Name = "everywhere")] bool isEverywhere = false)
    {
        var target = SignInPage.LocalPath(returnUrl);
        if (!IsSignedIn(context.User))
            return TypedResults.LocalRedirect(target);

        var sessionId = context.User.FindFirst(BffDefaults.SessionIdClaimType)?.Value;
        if (sessionId is null || sid is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sessionId), Encoding.UTF8.GetBytes(sid)))
            return Problems.Create(StatusCodes.Status400BadRequest, BffProblemCodes.LogoutSessionMismatch,
                "Logout needs the session id of the logoutUrl that /bff/user returns.");

        RememberedUser.Forget(context, bff.Value);
        // Cookie first, then the current login's scheme when it can sign out (OIDC: RP-initiated logout,
        // id_token_hint); back to target.
        var signInScheme = context.User.FindFirst(
            BffDefaults.SignInSchemeClaimType)?.Value ?? BffDefaults.OpenIdConnectScheme;
        var canSignOut = await schemes.GetSchemeAsync(
            signInScheme) is { } scheme && typeof(IAuthenticationSignOutHandler).IsAssignableFrom(
            scheme.HandlerType);
        ReturnToTheRegisteredUrl(context);
        var signOut = new AuthenticationProperties
        {
            RedirectUri = await SessionTenants.UrlInTenantAsync(
                context,
                SessionTenants.TenantOf(context, context.User),
                target),
        };
        signOut.Items[BffCookieHandler.SignedOutByUserItem] = "1";
        if (isEverywhere)
            signOut.Items[BffCookieHandler.EverywhereItem] = "1";
        return TypedResults.SignOut(signOut,
            canSignOut ? [BffDefaults.CookieScheme, signInScheme] : [BffDefaults.CookieScheme]);
    }

    private static async Task<IResult> User(
        HttpContext context,
        TimeProvider time,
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
        var signedInAt = SessionLifetime.SignedInAt(
            context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Properties);
        var lockAfter = SessionLifetime.SettingsOf(context, user).LockAfter;
        var profile = context.RequestServices.GetService<IBffUserProfiles>() is { } profiles
            ? await profiles.FindAsync(sub, context.RequestAborted)
            : null;
        return TypedResults.Ok(new BffUserResponse(
            sub,
            profile?.Name ?? user.Identity?.Name ?? sub,
            profile?.Email ?? user.FindFirst(BffClaims.Email)?.Value,
            tenantId,
            await TenantSlugOfAsync(context, tenantId),
            [.. user.FindAll(permissions.Value.ClaimType).Select(claim => claim.Value).Order(StringComparer.Ordinal)],
            new Uri(
                $"{context.Request.PathBase}{BffDefaults.LogoutPath}?sid={Uri.EscapeDataString(sessionId)}",
                UriKind.Relative))
        {
            // With the header alone, the app may still name a tenant on its API calls.
            IsTenantMissing = tenantId is null && SessionTenants.IsTenantOfPage(context),
            Language = profile?.Language,
            SignedInSecondsAgo = signedInAt is { } at ? (long)(time.GetUtcNow() - at).TotalSeconds : null,
            LockAfterSeconds = lockAfter > TimeSpan.Zero ? (long)lockAfter.TotalSeconds : null,
        });
    }

    private static async Task<string?> TenantSlugOfAsync(HttpContext context, string? tenantId) =>
        context.RequestServices.GetService<ITenantCatalog>() is { } catalog
            && TenantId.TryParse(tenantId, null, out var id)
            ? (await catalog.FindAsync(id, context.RequestAborted))?.Slug.Value
            : null;

    private static bool IsSignedIn(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;
}
