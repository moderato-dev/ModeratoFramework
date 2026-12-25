using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ManageUserSessions(
    IUserStore users,
    IUserSessionReadStore sessions
)
{
    public async Task<Result<PagedResult<UserSessionItem>, UserNotFoundError>> ListAsync(
        AppUserId userId,
        bool? isOpen,
        PageRequest page,
        CancellationToken cancellationToken) =>
        await users.IsEnabledAsync(userId.Value, cancellationToken) is null
            ? new UserNotFoundError(userId.Value)
            : await sessions.ListAsync(userId.Value, isOpen, page, cancellationToken);

    // One session, or null: all of them. One that has ended already is no error.
    public async Task<Result<UserNotFoundError>> EndAsync(
        AppUserId userId,
        Guid? sessionId,
        CancellationToken cancellationToken)
    {
        if (await users.IsEnabledAsync(userId.Value, cancellationToken) is null)
            return new UserNotFoundError(userId.Value);

        await sessions.EndAsync(userId.Value, sessionId, cancellationToken);
        return new Success();
    }
}
