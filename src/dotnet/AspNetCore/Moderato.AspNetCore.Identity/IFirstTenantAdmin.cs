using System.Security.Claims;

namespace Moderato.AspNetCore.Identity;

/// <summary>The first admin of a new tenant, named by e-mail address before that person ever signed in (#168). The
/// identity module implements it; asked at every sign-in through an identity provider, in the tenant of the
/// scope.</summary>
public interface IFirstTenantAdmin
{
    /// <summary>Whether this sign-in is the named person of a tenant that has no admin yet. Such a sign-in is let in
    /// whatever the sign-in policy says.</summary>
    /// <param name="signIn">The sign-in scheme's principal; only an address the provider verified counts.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask<bool> IsNamedAsync(ClaimsPrincipal signIn, CancellationToken ct);

    /// <summary>Makes the app user of that sign-in tenant admin; the name is then used up.</summary>
    /// <param name="user">The app user.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask ClaimAsync(AppUserId user, CancellationToken ct);
}
