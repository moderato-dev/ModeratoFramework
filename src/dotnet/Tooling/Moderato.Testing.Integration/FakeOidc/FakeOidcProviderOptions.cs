namespace Moderato.Testing.Integration;

/// <summary>The fake OpenID Connect provider (section <c>FakeOidc</c> when run as a process).</summary>
public sealed class FakeOidcProviderOptions
{
    /// <summary>The configuration section <see cref="FakeOidcHostingExtensions.AddFakeOidcProvider"/> binds.</summary>
    public const string SectionName = "FakeOidc";

    /// <summary>
    /// The issuer (<c>iss</c>, the app's authority); the endpoints live under its path. Default
    /// <c>http://localhost:5290</c>.
    /// </summary>
    public Uri Issuer { get; set; } = new("http://localhost:5290");

    /// <summary>The one client that may sign in.</summary>
    public string ClientId { get; set; } = "";

    /// <summary>The client's secret (<c>client_secret_post</c>); empty: a public client, PKCE only.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>The redirect URIs the client may use, exactly; <c>https://*.localhost:7180/...</c> allows one subdomain
    /// per tenant. Required: an unregistered one is refused.</summary>
    public IList<string> RedirectUris { get; } = [];

    /// <summary>Where the browser may return after sign-out, as in <see cref="RedirectUris"/>; an unregistered one is
    /// refused.</summary>
    public IList<string> PostLogoutRedirectUris { get; } = [];

    /// <summary>
    /// The claim with the user's roles; a dotted path (<c>realm_access.roles</c>) nests it. Default <c>roles</c>.
    /// </summary>
    public string RoleClaimType { get; set; } = "roles";

    /// <summary>The claim with the user's tenant. Default <c>tenant_id</c> (the BFF's default).</summary>
    public string TenantClaimType { get; set; } = "tenant_id";

    /// <summary>The ID token lifetime. Default 5 minutes.</summary>
    public TimeSpan TokenLifetime { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// A <c>personas.json</c> file (a JSON array of <see cref="FakeOidcUser"/>); its users are added to
    /// <see cref="Users"/>.
    /// </summary>
    public string? PersonasPath { get; set; }

    /// <summary>The users the sign-in page offers.</summary>
    public IList<FakeOidcUser> Users { get; } = [];
}
