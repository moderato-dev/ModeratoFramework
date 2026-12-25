using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

// What an administrator changes about a local account.
internal sealed class EditUser(
    IUserStore users,
    UserGuard guard,
    IOneTimePasswords passwords,
    ICurrentUser currentUser
)
{
    public async Task<Result<EditUserError>> EditAsync(
        AppUserId userId,
        EditUserRequest request,
        CancellationToken cancellationToken)
    {
        var allowed = await guard.CheckAsync(userId.Value, IdentityPermissions.UsersEdit, cancellationToken);
        if (allowed.IsFailure)
            return (EditUserError)allowed.Error;

        if (await users.FindAsync(userId.Value, cancellationToken) is not { } user)
            return (EditUserError)new UserNotFoundError(userId.Value);

        if (user.IsExternal)
            return (EditUserError)new ProfileReadOnlyError(userId.Value);

        var saved = await users.RenameAsync(userId.Value, request.DisplayName.Trim(), cancellationToken);
        return saved.IsFailure ? (EditUserError)saved.Error : new Success();
    }

    // Who has the password can sign in as the user: the guard refuses a user who may do more than the caller.
    public async Task<Result<OneTimePasswordResponse, OneTimePasswordError>> SetOneTimePasswordAsync(
        AppUserId userId,
        CancellationToken cancellationToken)
    {
        var allowed = await guard.CheckAsync(
            userId.Value,
            IdentityPermissions.UsersSetOneTimePassword,
            cancellationToken);
        if (allowed.IsFailure)
            return (OneTimePasswordError)allowed.Error;

        if (currentUser.UserId == userId.ToString())
            return (OneTimePasswordError)new OwnPasswordError();

        if (await users.FindAsync(userId.Value, cancellationToken) is not { } user)
            return (OneTimePasswordError)new UserNotFoundError(userId.Value);

        if (user.IsExternal)
            return (OneTimePasswordError)new NoLocalAccountError(userId.Value);

        var set = await passwords.SetAsync(userId.Value, cancellationToken);
        return set.IsFailure
            ? (OneTimePasswordError)set.Error
            : new OneTimePasswordResponse { Password = set.Value };
    }
}
