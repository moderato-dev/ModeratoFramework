using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.Authorization;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Units.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// OpenIddict checks the token; this handler checks its user and remembers that as long as the host allows. It
// also serves the protected resource metadata (RFC 9728) and client registration (RFC 7591), which OpenIddict does not.
[SuppressMessage("Performance", "CA1812", Justification = "Created by the authentication system.")]
internal sealed class AccessTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ConnectedUsers users,
    PersonalKeyChecks keys,
    PermissionGroups groups,
    IOptions<PermissionOptions> permissions,
    RememberedTokenChecks remembered,
    LiveConnections connections,
    ClientRegistrationEndpoint registration,
    TimeProvider time
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder),
    IAuthenticationRequestHandler
{
    private static readonly string[] BearerMethods = ["header"];

    public async Task<bool> HandleRequestAsync()
    {
        if (await registration.TryHandleAsync(Context))
            return true;

        if (!HttpMethods.IsGet(Request.Method)
            || !Request.Path.StartsWithSegments(
                AuthorizationServerDefaults.ProtectedResourceMetadataPath,
                out var resource)
            || SharedAddress.Of(Request).Base is not { } issuer)
            return false;

        await Response.WriteAsJsonAsync(
            new Dictionary<string, object>
            {
                ["resource"] = resource.HasValue ? UrlOf(resource) : issuer.AbsoluteUri,
                ["authorization_servers"] = new[] { issuer.AbsoluteUri },
                ["bearer_methods_supported"] = BearerMethods,
                ["scopes_supported"] = groups.Names,
            },
            Context.RequestAborted);
        return true;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (AccessTokenScheme.TokenIn(Request) is not { } token || SharedAddress.Of(Request).Base is not { } issuer)
            return AuthenticateResult.NoResult();

        if (PersonalKeys.Parse(token) is { } key)
            return await AuthenticateKeyAsync(key.Id, key.Hash);

        if (remembered.Find(token, issuer) is { } known)
        {
            // Asked at every call, whatever is remembered: another instance may have ended the connection.
            return await connections.IsLiveAsync(known.TokenId, Context.RequestAborted)
                ? Success(known.Principal)
                : AuthenticateResult.Fail("The access token is not valid.");
        }

        var checkedAt = time.GetUtcNow();
        var result = await Context.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (result.Principal is not { } accepted)
            return AuthenticateResult.Fail("The access token is not valid.");

        if (await users.FindAsync(accepted, Context.RequestAborted) is not { } user)
            return AuthenticateResult.Fail("The user of the access token can no longer use the app.");

        var principal = PrincipalOf(accepted, user);
        if (Guid.TryParse(accepted.GetTokenId(), out var tokenId))
        {
            remembered.Add(
                token,
                issuer,
                principal,
                tokenId,
                checkedAt,
                accepted.GetExpirationDate() ?? checkedAt);
        }

        return Success(principal);
    }

    // Checked at every call: a revoked key, a blocked user or a suspended tenant stops it at once.
    private async Task<AuthenticateResult> AuthenticateKeyAsync(Guid id, byte[] hash)
    {
        if (await keys.FindAsync(id, hash, Context.RequestAborted) is not { } key)
            return AuthenticateResult.Fail("The access token is not valid.");

        var tenants = key.TenantIds;
        string? tenant = tenants.Length == 1 ? tenants[0] : null;
        if (tenants.Length > 0
            && Context.RequestServices.GetService<RequestTenantFinder>() is { } finder
            && (await finder.FindAsync(Context, Context.RequestAborted)).Tenant is { } named)
        {
            tenant = named.Id.ToString();
            if (!tenants.Contains(tenant, StringComparer.OrdinalIgnoreCase))
                return AuthenticateResult.Fail("The key is not for this tenant.");
        }

        var limit = keys.Limits.For(tenant is null ? key.TenantIds : [tenant]);
        if (!limit.IsAllowed || !keys.IsWithinLifetime(key, limit))
            return AuthenticateResult.Fail("Personal keys are not allowed any more here.");

        var claims = new List<Claim>
        {
            new(Claims.Subject, key.UserId),
            new(Claims.ClientId, PersonalKeys.ClientIdOf(key.Id)),
            new(ApplicationKinds.ChannelClaimType, ApplicationKinds.ChannelOf(ApplicationKind.PersonalKey)),
            new(ConnectedUsers.SchemeClaimType, key.Scheme),
        };
        if (tenant is not null)
            claims.Add(new Claim(users.TenantClaimType, tenant));
        if (key.UnitIds is { Length: > 0 } units)
        {
            // Nothing else enforces the units: without them a limited key would work everywhere.
            if (!PersonalKeyUnits.AreRegistered(Context.RequestServices))
                return AuthenticateResult.Fail("The key is limited to units, which this app does not have.");

            Context.Features.Set(new CredentialUnitsFeature(units));
        }

        var accepted = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        accepted.SetScopes(key.GroupNames.Where(limit.Groups.Contains));
        if (await users.FindAsync(accepted, Context.RequestAborted) is not { } user)
            return AuthenticateResult.Fail("The user of the key can no longer use the app.");

        return Success(PrincipalOf(accepted, user));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var isRefused = (await HandleAuthenticateOnceSafeAsync()).Failure is not null;
        var root = SharedAddress.PathBaseOf(Request).ToUriComponent();
        var endpoint = $"{Request.PathBase.ToUriComponent()[root.Length..]}{Request.Path.ToUriComponent()}";
        var metadata = $"{UrlOf(AuthorizationServerDefaults.ProtectedResourceMetadataPath)}{endpoint}";
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate =
            $"Bearer {(isRefused ? "error=\"invalid_token\", " : "")}resource_metadata=\"{metadata}\"";
    }

    // Without the token's own bookkeeping claims. The permissions: what the user may do now, within the token's groups.
    private ClaimsPrincipal PrincipalOf(ClaimsPrincipal accepted, ConnectedUser user)
    {
        string[] kept =
            [Claims.Subject, Claims.Name, Claims.ClientId, ApplicationKinds.ChannelClaimType, users.TenantClaimType];
        var allowed = groups.PermissionsOf(accepted.GetScopes());
        var claims = accepted.Claims.Where(claim => kept.Contains(claim.Type))
            .Select(claim => new Claim(claim.Type, claim.Value))
            .Append(new Claim(ModeratoClaimTypes.PermissionLimit, string.Join(' ', allowed)))
            .Concat(user.Permissions.Where(allowed.Contains).Select(
                permission => new Claim(permissions.Value.ClaimType, permission)))
            .Concat(user.User.Roles.Union(user.User.UnitRoles).Select(
                role => new Claim(BffDefaults.RoleClaimType, role)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name, Claims.Name, Claims.Role));
    }

    private AuthenticateResult Success(ClaimsPrincipal principal)
    {
        if (principal.FindFirst(users.TenantClaimType) is { } tenant)
            Context.Features.Set(new CredentialTenantFeature(tenant.Value));

        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    private string UrlOf(PathString path) =>
        $"{Request.Scheme}://{Request.Host.ToUriComponent()}{SharedAddress.PathBaseOf(Request).ToUriComponent()}"
        + path.ToUriComponent();
}
