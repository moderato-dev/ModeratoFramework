using System.Security.Claims;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// The one origin of an app user's roles per app/environment (ADR-0036): <see cref="DatabaseRoleSource"/> (the default),
/// <see cref="ClaimsRoleSource"/>, or an own type (<c>UseRoleSource&lt;T&gt;()</c>). Asked at each sign-in (the result is copied
/// onto the app user) and at each role refresh.
/// </summary>
public interface IRoleSource
{
    /// <summary>The roles of an app user.</summary>
    /// <param name="user">The app user id.</param>
    /// <param name="signIn">At sign-in the scheme's principal (its claims and the <c>bff_scheme</c> claim); at a role refresh the session's principal.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The roles.</returns>
    ValueTask<IReadOnlyList<string>> GetRolesAsync(AppUserId user, ClaimsPrincipal signIn, CancellationToken ct);
}
