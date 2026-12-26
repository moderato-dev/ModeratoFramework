namespace Moderato.AspNetCore.Identity;

/// <summary>What an app user may do now, for a caller without a session (an access token).</summary>
public interface IAppUserPermissions
{
    /// <summary>The permissions of the user's roles, as a session gets them at a role refresh: the role source is asked
    /// again and its roles are stored on the app user. Call it in a scope of the user's tenant.</summary>
    /// <param name="user">The app user.</param>
    /// <param name="scheme">The sign-in scheme of the session the caller connected from.</param>
    /// <param name="ct">The cancellation token.</param>
    ValueTask<IReadOnlyList<string>> GetAsync(AppUser user, string scheme, CancellationToken ct);
}
