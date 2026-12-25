using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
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
    IOpenIddictAuthorizationManager authorizations,
    ConnectedUsers users,
    McpClientAccess access,
    Consents consents,
    PendingConnections pending,
    PermissionGroups groups,
    IServiceProvider services,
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
            if (await SessionTenants.UrlInOpenTenantAsync(http, PendingConnections.Split(http.Request).Url) is { } url)
            {
                http.Response.Headers.CacheControl = "no-store";
                http.Response.Redirect($"{http.Request.PathBase.ToUriComponent()}{url}");
                context.HandleRequest();
                return;
            }

            if (context.Request.HasPromptValue(PromptValues.None))
                context.Reject(Errors.LoginRequired, "The user is not signed in.");
            else
            {
                await SignInFirstAsync(http);
                context.HandleRequest();
            }

            return;
        }

        if (users.OwnerOf(signedIn)?.TenantId is null && TenantChoice.IsPossible(http))
        {
            if (context.Request.HasPromptValue(PromptValues.None))
                context.Reject(Errors.InteractionRequired, "The user must choose a tenant.");
            else
            {
                await AskAsync(http, new PendingConnection(PendingConnections.Split(http.Request).Url));
                context.HandleRequest();
            }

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

        if (application is null || await users.FindAsync(signedIn, http.RequestAborted) is not { } user)
        {
            context.Reject(Errors.AccessDenied, "The user cannot connect a client: blocked, or in no tenant.");
            return;
        }

        var scopes = await applications.HasConsentTypeAsync(application, ConsentTypes.Implicit, ct)
            ? context.Request.GetScopes()
            : await AgreedScopesAsync(context, http, application, users.OwnerOf(signedIn)!);
        if (scopes is { } agreed)
        {
            var principal = PrincipalOf(context.Request, agreed, user.User, signedIn);
            principal.SetAuthorizationId(await StartConnectionAsync(application, principal, agreed, ct));
            context.SignIn(principal);
        }
    }

    // The tenant of the connection is on its authorization: the tokens are opaque.
    private async Task<string> StartConnectionAsync(
        object application,
        ClaimsPrincipal principal,
        ImmutableArray<string> scopes,
        CancellationToken ct)
    {
        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await applications.GetIdAsync(application, ct),
            CreationDate = time.GetUtcNow(),
            Status = Statuses.Valid,
            Subject = principal.GetClaim(Claims.Subject),
            Type = AuthorizationTypes.AdHoc,
        };
        descriptor.Scopes.UnionWith(scopes);
        ConnectionTenants.Set(descriptor.Properties, principal.GetClaim(users.TenantClaimType));
        return (await authorizations.GetIdAsync(await authorizations.CreateAsync(descriptor, ct), ct))!;
    }

    // Null: the request is answered, with the question or a refusal.
    private async Task<ImmutableArray<string>?> AgreedScopesAsync(
        OpenIddictServerEvents.HandleAuthorizationRequestContext context,
        HttpContext http,
        object application,
        ConsentOwner owner)
    {
        var ct = http.RequestAborted;
        var requested = context.Request.GetScopes();
        string[] asked = [.. requested.Where(groups.Names.Contains).Distinct(StringComparer.Ordinal)];
        var (url, id) = PendingConnections.Split(http.Request);
        if (id is not null
            && await pending.FindAsync(id, url, ct) is { Consent: { Answer: { } answer } consent }
            && consent.Owner == owner)
        {
            await pending.RemoveAsync(id, ct);
            if (answer.Granted is not { } granted)
            {
                context.Reject(Errors.AccessDenied, "The user did not give the application access.");
                return null;
            }

            await consents.RememberAsync(application, owner, asked, granted, ct);
            await ConsentEvents.GivenAsync(services, owner, context.Request.ClientId!, granted, ct);
            return ScopesOf(granted);
        }

        var isAskedAgain = context.Request.HasPromptValue(PromptValues.Consent);
        if (!isAskedAgain && await consents.FindAsync(application, owner, asked, ct) is { } remembered)
            return ScopesOf(remembered);

        if (context.Request.HasPromptValue(PromptValues.None))
        {
            context.Reject(Errors.ConsentRequired, "The user must give the application access first.");
            return null;
        }

        await AskAsync(
            http,
            new PendingConnection(
                url,
                new PendingConsent(owner, context.Request.ClientId!, context.Request.RedirectUri, asked)));
        context.HandleRequest();
        return null;

        ImmutableArray<string> ScopesOf(IReadOnlyList<string> granted) =>
            [.. requested.Where(scope => !asked.Contains(scope) || granted.Contains(scope))];
    }

    private async Task AskAsync(HttpContext http, PendingConnection connection)
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Redirect(
            SignInPage.UrlOf(http.Request, await pending.AddAsync(connection, http.RequestAborted), tenant: null));
    }

    private ClaimsPrincipal PrincipalOf(
        OpenIddictRequest request,
        ImmutableArray<string> scopes,
        AppUser user,
        ClaimsPrincipal session)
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
        identity.SetScopes(scopes);
        identity.SetResources(request.GetResources());
        // Without a destination a claim stays in the refresh token.
        identity.SetDestinations(claim => claim.Type == ConnectedAtClaimType ? [] : [Destinations.AccessToken]);
        return new ClaimsPrincipal(identity);
    }

    private async Task SignInFirstAsync(HttpContext http)
    {
        var request = http.Request;
        var here = PendingConnections.Split(request).Url;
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

        if (await IsTenantChosenFirstAsync(http))
        {
            await AskAsync(http, new PendingConnection(here));
            return;
        }

        http.Response.Redirect($"{pathBase}{BffDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(here)}");
    }

    // Users of one tenant only: without the tenant the sign-in does not know them. Else the identity provider names it.
    private async Task<bool> IsTenantChosenFirstAsync(HttpContext http) =>
        TenantChoice.IsPossible(http)
        && await SessionTenants.TenantOfRequestAsync(http, http.RequestAborted) is null
        && (services.GetRequiredService<IAppUserStore>().HasUsersPerTenant
            || (await TenantChoice.SignedInToAsync(http)).Count > 0);
}
