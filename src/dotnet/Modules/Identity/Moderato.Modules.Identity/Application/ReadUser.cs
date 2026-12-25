using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ReadUser(
    IUserStore users,
    IRoleAssignmentStore assignments,
    UserReach reach,
    ICurrentUser currentUser
)
{
    public async Task<Result<UserResponse, UserNotFoundError>> GetAsync(
        AppUserId userId,
        CancellationToken cancellationToken)
    {
        if (await users.FindAsync(userId.Value, cancellationToken) is not { } user
            || !await IsInReachAsync(userId.Value, cancellationToken))
        {
            return new UserNotFoundError(userId.Value);
        }

        return user.ToResponse(isOwnAccount: currentUser.UserId == user.Id.ToString());
    }

    // As the list of users: for an administrator of a unit the others do not exist.
    private async Task<bool> IsInReachAsync(Guid userId, CancellationToken cancellationToken) =>
        await reach.GetAsync(IdentityPermissions.UsersRead, cancellationToken) is not { } units
        || (await assignments.GetAsync(userId, cancellationToken) ?? [])
            .Any(role => role.UnitId is { } unit && units.Contains(unit));
}
