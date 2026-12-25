namespace Moderato.AspNetCore.Identity;

/// <summary>Ends what a blocked user can still get in with besides a session, such as the tokens of a connected
/// application. The identity module calls every registered one when a user is blocked, with its endpoints, the app user
/// store or <c>UserManager</c>: unblocking brings nothing back. A blocked user is refused anyway.</summary>
public interface IUserAccessEnder
{
    /// <summary>Ends it all; nothing to end is no error, and it can be asked again.</summary>
    Task EndAsync(AppUserId user, CancellationToken ct);
}
