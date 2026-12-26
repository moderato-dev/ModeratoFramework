using System.Security.Claims;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// The one origin of an app user's roles per app/environment (ADR-0036): <see cref="DatabaseRoleSource"/> (the
/// default), <see cref="ClaimsRoleSource"/>, or an own type (<c>UseRoleSource&lt;T&gt;()</c>). Asked at each sign-in
/// and at each role refresh; the result is copied onto the app user, except roles that come from the store.
/// </summary>
public interface IRoleSource
{
    /// <summary>The roles of an app user.</summary>
    /// <returns>The roles.</returns>
    ValueTask<IReadOnlyList<string>> GetRolesAsync(
        AppUserId user,
        string scheme,
        ClaimsPrincipal? signIn,
        CancellationToken ct);
}
