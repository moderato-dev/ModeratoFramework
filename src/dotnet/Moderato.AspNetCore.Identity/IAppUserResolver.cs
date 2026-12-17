using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// Resolves (finds or creates) the app user of a sign-in whose login is unknown (ADR-0036), e.g. by a student number claim.
/// Registered explicitly (<c>UseAppUserResolver&lt;T&gt;()</c>); the login is then added to that app user. Returning
/// <see langword="null"/> leaves the decision to the scheme's sign-in policy.
/// </summary>
public interface IAppUserResolver
{
    /// <summary>Resolves the app user of an unknown login.</summary>
    /// <param name="login">The unknown login.</param>
    /// <param name="signIn">The sign-in scheme's principal (e.g. the ID token's claims).</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The app user id, or <see langword="null"/>.</returns>
    ValueTask<AppUserId?> ResolveAsync(UserLoginInfo login, ClaimsPrincipal signIn, CancellationToken ct);
}
