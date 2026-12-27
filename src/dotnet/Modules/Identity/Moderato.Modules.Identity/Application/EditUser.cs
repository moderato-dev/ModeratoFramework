using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

// What an administrator changes about a local account.
internal sealed class EditUser(
    IUserStore users,
    UserGuard guard,
    IOneTimePasswords passwords,
    ICurrentUser currentUser,
    IAuditScopeFactory audits
)
{
    public async Task<Result<EditUserError>> EditAsync(
        AppUserId userId,
        EditUserRequest request,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.user-edited");

        var allowed = await guard.CheckAsync(userId.Value, IdentityPermissions.UsersEdit, cancellationToken);
        if (allowed.IsFailure)
            return allowed.Failure;

        if (await users.FindAsync(userId.Value, cancellationToken) is not { } user)
            return new UserNotFoundError(userId.Value);

        if (user.IsExternal)
            return new ProfileReadOnlyError(userId.Value);

        var saved = await users.RenameAsync(userId.Value, request.DisplayName.Trim(), cancellationToken);
        return saved.IsFailure ? saved.Failure : new Success();
    }

    // Who has the password can sign in as the user: the guard refuses a user who may do more than the caller.
    public async Task<Result<OneTimePasswordResponse, OneTimePasswordError>> SetOneTimePasswordAsync(
        AppUserId userId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.one-time-password-set");

        var allowed = await guard.CheckAsync(
            userId.Value,
            IdentityPermissions.UsersSetOneTimePassword,
            cancellationToken);
        if (allowed.IsFailure)
            return allowed.Failure;

        if (currentUser.UserId == userId.ToString())
            return new OwnPasswordError();

        if (await users.FindAsync(userId.Value, cancellationToken) is not { } user)
            return new UserNotFoundError(userId.Value);

        if (user.IsExternal)
            return new NoLocalAccountError(userId.Value);

        var set = await passwords.SetAsync(userId.Value, cancellationToken);
        return set.IsFailure
            ? set.Failure
            : new OneTimePasswordResponse { Password = set.Value };
    }
}
