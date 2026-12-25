using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ManageUsers(
    IUserStore users,
    UserGuard guard,
    ICurrentUser currentUser
)
{
    public Task<Result<SwitchUserError>> DisableAsync(AppUserId userId, CancellationToken cancellationToken) =>
        SwitchAsync(userId.Value, isEnabled: false, cancellationToken);

    public Task<Result<SwitchUserError>> EnableAsync(AppUserId userId, CancellationToken cancellationToken) =>
        SwitchAsync(userId.Value, isEnabled: true, cancellationToken);

    // One by one: a user that is refused does not stop the others.
    public async Task<IReadOnlyList<(Guid UserId, SwitchUserError Error)>> SwitchAsync(
        IReadOnlyList<Guid> userIds,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        var refused = new List<(Guid, SwitchUserError)>();
        foreach (var userId in userIds.Distinct())
        {
            var switched = await SwitchAsync(userId, isEnabled, cancellationToken);
            if (switched.IsFailure)
                refused.Add((userId, switched.Error));
        }

        return refused;
    }

    // As with roles: nobody decides over permissions that they do not have themselves.
    private async Task<Result<SwitchUserError>> SwitchAsync(
        Guid userId,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        if (await users.IsEnabledAsync(userId, cancellationToken) is not { } current)
            return (SwitchUserError)new UserNotFoundError(userId);

        var allowed = await guard.CheckAsync(
            userId,
            isEnabled ? IdentityPermissions.UsersEnable : IdentityPermissions.UsersDisable,
            cancellationToken);
        if (allowed.IsFailure)
            return (SwitchUserError)allowed.Error;

        if (!isEnabled && currentUser.UserId == userId.ToString())
            return (SwitchUserError)new OwnAccountError();

        // Blocking again is a retry: ending the tokens of the user may have failed.
        if (isEnabled && current)
            return new Success();

        var saved = await users.SetEnabledAsync(userId, isEnabled, cancellationToken);
        return saved.IsFailure ? (SwitchUserError)saved.Error : new Success();
    }
}
