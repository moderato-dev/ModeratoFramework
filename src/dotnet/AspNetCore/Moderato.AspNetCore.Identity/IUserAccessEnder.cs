namespace Moderato.AspNetCore.Identity;

/// <summary>Ends what a blocked user can still get in with besides a session, such as the tokens of a connected
/// application. The identity module calls every registered one when a user is blocked, with its endpoints, the app user
/// store or <c>UserManager</c>: unblocking brings nothing back. A blocked user is refused anyway.</summary>
public interface IUserAccessEnder
{
    /// <summary>Ends it all; nothing to end is no error, and it can be asked again.</summary>
    Task EndAsync(AppUserId user, CancellationToken ct);

    /// <summary>The user, or an administrator for them, changed the password: ends what must not outlive the old one.
    /// The sessions ended with the change itself. Default: nothing.</summary>
    /// <param name="user">The app user id.</param>
    /// <param name="ct">The cancellation token.</param>
    Task EndAfterPasswordChangeAsync(AppUserId user, CancellationToken ct) => Task.CompletedTask;
}
