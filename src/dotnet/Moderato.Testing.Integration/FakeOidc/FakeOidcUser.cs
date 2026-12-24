using System.Text.Json.Nodes;

namespace Moderato.Testing.Integration;

/// <summary>A user the fake OpenID Connect provider signs in: a persona of <c>personas.json</c> (ADR-0036, <c>{ "id",
/// "name", "tenant", "tenantId", "roles": [] }</c>). <see cref="Id"/> becomes <c>sub</c>.</summary>
/// <param name="Id">The subject (<c>sub</c>, also <c>preferred_username</c>).</param>
/// <param name="Name">The display name (<c>name</c>).</param>
public sealed record FakeOidcUser(string Id, string Name)
{
    /// <summary>The tenant's slug, shown next to the user on the sign-in page; never issued.</summary>
    public string? Tenant { get; init; }

    /// <summary>
    /// The tenant id, issued as <see cref="FakeOidcProviderOptions.TenantClaimType"/>; none: no tenant claim.
    /// </summary>
    public Guid? TenantId { get; init; }

    /// <summary>The identity provider roles, issued at <see cref="FakeOidcProviderOptions.RoleClaimType"/>.</summary>
    public IReadOnlyList<string> Roles { get; init; } = [];

    /// <summary>The email address (<c>email</c>); none: no claim.</summary>
    public string? Email { get; init; }

    /// <summary>Whether the provider confirmed <see cref="Email"/> (<c>email_verified</c>).</summary>
    public bool IsEmailVerified { get; init; } = true;

    /// <summary>
    /// More ID token claims (e.g. a <c>groups</c> array); a claim the provider already issues is not overridden.
    /// </summary>
    public JsonObject? Claims { get; init; }
}
