using System.Security.Claims;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// The one origin of an app user's roles per app/environment (ADR-0036): <see cref="DatabaseRoleSource"/> (the
/// default), <see cref="ClaimsRoleSource"/>, or an own type (<c>UseRoleSource&lt;T&gt;()</c>). Asked at each sign-in
/// (the result is copied onto the app user) and at each role refresh.
/// </summary>
public interface IRoleSource
{
    /// <summary>The roles of an app user.</summary>
    /// <param name="user">The app user id.</param>
    /// <param name="scheme">The sign-in scheme of the sign-in or session (set by the framework, never read from an
    /// identity provider claim).</param>
    /// <param name="signIn">At sign-in the scheme's principal (the identity provider's claims); <see langword="null"/>
    /// at a role refresh.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The roles.</returns>
    ValueTask<IReadOnlyList<string>> GetRolesAsync(
        AppUserId user,
        string scheme,
        ClaimsPrincipal? signIn,
        CancellationToken ct);
}
