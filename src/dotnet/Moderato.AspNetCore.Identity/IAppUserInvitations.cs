using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

/// <summary>Accepts invitations at a sign-in through an identity provider (ADR-0036); the identity module implements
/// it. Asked only when the sign-in started from the link of an invitation, in the tenant of the scope.</summary>
public interface IAppUserInvitations
{
    /// <summary>Whether this person can accept the invitation now.</summary>
    /// <param name="token">The token of the link.</param>
    /// <param name="signIn">The sign-in scheme's principal.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask<bool> CanAcceptAsync(string token, ClaimsPrincipal signIn, CancellationToken ct);

    /// <summary>Uses the invitation: its roles go to the app user, who is created when there is none yet, all in one
    /// transaction. False: refused, and nothing is stored.</summary>
    /// <param name="token">The token of the link.</param>
    /// <param name="signIn">The sign-in scheme's principal.</param>
    /// <param name="login">The login of the sign-in.</param>
    /// <param name="displayName">The name of a new app user.</param>
    /// <param name="user">The app user the login has already.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask<bool> AcceptAsync(
        string token,
        ClaimsPrincipal signIn,
        UserLoginInfo login,
        string displayName,
        AppUser? user,
        CancellationToken ct);
}
