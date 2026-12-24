using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.MultiTenancy;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// OpenIddict checks the token; this handler checks its user and remembers the answer as long as the host allows. It
// also serves the protected resource metadata (RFC 9728), which OpenIddict does not.
[SuppressMessage("Performance", "CA1812", Justification = "Created by the authentication system.")]
internal sealed class AccessTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ConnectedUsers users,
    RememberedTokenChecks remembered,
    TimeProvider time
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder),
    IAuthenticationRequestHandler
{
    private const string Prefix = "Bearer ";
    private static readonly string[] BearerMethods = ["header"];

    public async Task<bool> HandleRequestAsync()
    {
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
            },
            Context.RequestAborted);
        return true;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Token() is not { } token || SharedAddress.Of(Request).Base is not { } issuer)
            return AuthenticateResult.NoResult();

        if (remembered.Find(token, issuer) is { } known)
            return Success(known);

        var checkedAt = time.GetUtcNow();
        var result = await Context.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (result.Principal is not { } accepted)
            return AuthenticateResult.Fail("The access token is not valid.");

        if (await users.FindAsync(accepted, Context.RequestAborted) is null)
            return AuthenticateResult.Fail("The user of the access token can no longer use the app.");

        var principal = PrincipalOf(accepted);
        remembered.Add(token, issuer, principal, checkedAt, accepted.GetExpirationDate() ?? checkedAt);
        return Success(principal);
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

    private string? Token() =>
        Request.Headers.Authorization is [{ } header] && header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
            ? header[Prefix.Length..].Trim()
            : null;

    // Without the token's own bookkeeping claims.
    private ClaimsPrincipal PrincipalOf(ClaimsPrincipal accepted)
    {
        string[] kept = [Claims.Subject, Claims.Name, users.TenantClaimType];
        return new ClaimsPrincipal(
            new ClaimsIdentity(
                accepted.Claims.Where(claim => kept.Contains(claim.Type)).Select(
                    claim => new Claim(claim.Type, claim.Value)),
                Scheme.Name,
                Claims.Name,
                Claims.Role));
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
