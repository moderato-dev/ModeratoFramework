using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ReadUser(
    IUserStore users,
    UserReach reach,
    ICurrentUser currentUser
)
{
    public async Task<Result<UserResponse, UserNotFoundError>> GetAsync(
        AppUserId userId,
        CancellationToken cancellationToken)
    {
        if (await users.FindAsync(userId.Value, cancellationToken) is not { } user
            || !await reach.ContainsAsync(userId.Value, IdentityPermissions.UsersRead, cancellationToken))
        {
            return new UserNotFoundError(userId.Value);
        }

        return user.ToResponse(isOwnAccount: currentUser.UserId == user.Id.ToString());
    }
}
