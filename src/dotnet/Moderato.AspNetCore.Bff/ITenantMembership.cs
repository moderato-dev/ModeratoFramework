using System.Security.Claims;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

/// <summary>Who belongs to a tenant when the identity provider does not say so. Asked at an OpenID Connect sign-in for
/// a named tenant when the ID token names no tenant at all; without an implementation such a sign-in is refused.
/// <c>AddModeratoIdentity</c> registers one: the app user store decides (ADR-0062).</summary>
public interface ITenantMembership
{
    /// <summary>Whether this person may sign in to the tenant.</summary>
    /// <param name="signIn">The ID token's claims.</param>
    /// <param name="scheme">The sign-in scheme.</param>
    /// <param name="tenant">The tenant the sign-in asked for.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask<bool> IsMemberAsync(ClaimsPrincipal signIn, string scheme, TenantId tenant, CancellationToken ct);
}
