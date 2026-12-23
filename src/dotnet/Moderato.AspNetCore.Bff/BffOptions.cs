using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// The BFF (section <c>Moderato:Bff</c>): the identity provider (any OpenID Connect provider: Entra ID in Azure, the
/// fake provider locally), the mapping of its claims to the Moderato claims, and the session lifetime. Validated at
/// start.
/// </summary>
public sealed class BffOptions
{
    /// <summary>
    /// The issuer URL, e.g. <c>http://localhost:5290</c> (the fake OIDC provider) or
    /// <c>https://login.microsoftonline.com/{tenant}/v2.0</c>. HTTPS, except on loopback. Empty: OpenID Connect is off,
    /// allowed only with an additional sign-in scheme (e.g. <c>windows</c>).
    /// </summary>
    public string Authority { get; set; } = "";

    /// <summary>Whether OpenID Connect is a sign-in scheme: <see cref="Authority"/> is set.</summary>
    internal bool HasOpenIdConnect => !string.IsNullOrEmpty(Authority);

    /// <summary>The client id registered at the identity provider.</summary>
    public string ClientId { get; set; } = "";

    /// <summary>
    /// The client secret of a confidential client: from configuration only (user secrets locally, a Key Vault reference
    /// in Azure), never in code. Empty: a public client (PKCE only).
    /// </summary>
    public string? ClientSecret { get; set; }

    /// <summary>Scopes requested on top of <c>openid profile email</c>.</summary>
    public IList<string> AdditionalScopes { get; } = [];

    /// <summary>
    /// Sign-in schemes next to OpenID Connect (ADR-0036), e.g. <c>persona</c>: each signs into the BFF cookie
    /// (<c>/bff/login?scheme=&lt;name&gt;</c>) and is listed by <c>/bff/schemes</c>. Registered by the package that
    /// adds the handler.
    /// </summary>
    public IList<string> AdditionalSignInSchemes { get; } = [];

    /// <summary>
    /// The ID token claim with the user's roles: a claim type (<c>roles</c>, Entra ID app roles), or a path into a JSON
    /// claim (<c>realm_access.roles</c>, <c>resource_access.{client}.roles</c>: Keycloak). Default <c>roles</c>.
    /// </summary>
    public string RoleClaimType { get; set; } = "roles";

    /// <summary>
    /// Identity provider role → Moderato permissions (<c>"teller": ["accounts.read", "accounts.open"]</c>). Explicit:
    /// an unmapped role grants nothing, and the roles themselves do not reach the session.
    /// </summary>
    public IDictionary<string, IList<string>> RolePermissions { get; } = new Dictionary<string, IList<string>>(
        StringComparer.Ordinal);

    /// <summary>
    /// The ID token claim with the user's tenant id; it becomes the tenant claim of tenant resolution. Default
    /// <c>tenant_id</c>.
    /// </summary>
    public string TenantClaimType { get; set; } = "tenant_id";

    /// <summary>
    /// The session ends after this long without a request (sliding). Default 30 days (ADR-0047): the app-like sign-in.
    /// </summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// The session ends this long after sign-in, active or not. Default 90 days. At least <see cref="IdleTimeout"/>.
    /// </summary>
    public TimeSpan AbsoluteLifetime { get; set; } = TimeSpan.FromDays(90);

    /// <summary>
    /// The session cookie's name; starts with <c>__Host-</c> (Secure, path <c>/</c>, no domain). Cookies ignore the
    /// port: give apps that share a host name (localhost) their own name.
    /// </summary>
    public string CookieName { get; set; } = "__Host-bff";

    /// <summary>The limits of the local sign-in post (<c>AddModeratoBffLocalSignIn</c>).</summary>
    public BffLocalSignInRateLimitOptions LocalSignInRateLimit { get; } = new();
}

/// <summary>Start-time validation of <see cref="BffOptions"/>.</summary>
internal sealed class BffOptionsValidator(
    IHostEnvironment environment,
    IAuthenticationSchemeProvider schemes
) : IValidateOptions<BffOptions>
{
    public ValidateOptionsResult Validate(string? name, BffOptions options)
    {
        var failures = new List<string>();
        if (AuthorityFailure(options) is { } authorityFailure)
            failures.Add(authorityFailure);
        if (options.HasOpenIdConnect && string.IsNullOrWhiteSpace(options.ClientId))
            failures.Add($"{BffDefaults.SectionName}:ClientId is required.");
        if (string.IsNullOrWhiteSpace(options.RoleClaimType))
            failures.Add($"{BffDefaults.SectionName}:RoleClaimType is required.");
        if (string.IsNullOrWhiteSpace(options.TenantClaimType))
            failures.Add($"{BffDefaults.SectionName}:TenantClaimType is required.");
        if (options.IdleTimeout <= TimeSpan.Zero)
            failures.Add($"{BffDefaults.SectionName}:IdleTimeout must be positive.");
        if (options.AbsoluteLifetime < options.IdleTimeout)
            failures.Add($"{BffDefaults.SectionName}:AbsoluteLifetime must be at least IdleTimeout.");
        if (!options.CookieName.StartsWith("__Host-", StringComparison.Ordinal))
            failures.Add($"{BffDefaults.SectionName}:CookieName must start with __Host-.");
        failures.AddRange(RateLimitFailures(options.LocalSignInRateLimit));
        failures.AddRange(UnregisteredSignInSchemes(options));
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>
    /// Every additional sign-in scheme names a registered authentication scheme (a typo would offer a dead login).
    /// </summary>
    private static IEnumerable<string> RateLimitFailures(BffLocalSignInRateLimitOptions limits)
    {
        const string section = $"{BffDefaults.SectionName}:{nameof(BffOptions.LocalSignInRateLimit)}";
        if (limits.UserNamePermitLimit <= 0)
            yield return $"{section}:{nameof(limits.UserNamePermitLimit)} must be positive.";

        if (limits.UserNameWindow <= TimeSpan.Zero)
            yield return $"{section}:{nameof(limits.UserNameWindow)} must be positive.";

        if (limits.IpPermitLimit <= 0)
            yield return $"{section}:{nameof(limits.IpPermitLimit)} must be positive.";

        if (limits.IpWindow <= TimeSpan.Zero)
            yield return $"{section}:{nameof(limits.IpWindow)} must be positive.";
    }

    private IEnumerable<string> UnregisteredSignInSchemes(BffOptions options)
    {
        // Blocking is fine: the built-in AuthenticationSchemeProvider answers from its in-memory options,
        // synchronously.
        var registered = schemes.GetAllSchemesAsync().GetAwaiter().GetResult().Select(scheme => scheme.Name).ToHashSet(
            StringComparer.Ordinal);
        return options.AdditionalSignInSchemes.Where(scheme => !registered.Contains(scheme))
            .Select(
                scheme => $"{BffDefaults.SectionName}:AdditionalSignInSchemes '{scheme}' is not a registered "
                    + "authentication scheme.")
            .Concat(options.AdditionalSignInSchemes.Where(scheme => scheme == BffDefaults.CookieScheme)
                .Select(
                    scheme => $"{BffDefaults.SectionName}:AdditionalSignInSchemes '{scheme}' is the session cookie "
                        + "scheme itself, not a sign-in."));
    }

    private string? AuthorityFailure(BffOptions options)
    {
        if (!options.HasOpenIdConnect && options.AdditionalSignInSchemes.Count > 0)
            return null;   // OpenID Connect is off: another sign-in scheme (windows) is the way in

        if (!Uri.TryCreate(options.Authority, UriKind.Absolute, out var authority)
            || (authority.Scheme != Uri.UriSchemeHttps
            && !(authority.Scheme == Uri.UriSchemeHttp && authority.IsLoopback)))
            return $"{BffDefaults.SectionName}:Authority must be an absolute HTTPS URL (plain HTTP only on loopback, "
                + "for the local fake OIDC provider).";

        if (authority.IsLoopback && !environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            return $"{BffDefaults.SectionName}:Authority is a loopback address, allowed only in the Development and "
                + $"Testing environments (this is {environment.EnvironmentName}): use the real identity provider.";

        return null;
    }
}
