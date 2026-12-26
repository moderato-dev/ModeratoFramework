using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

// Who has the logins has the account: a person decides, never an AI client.
[OnlyInApp]
internal sealed class ManageLogins(
    ILoginStore logins,
    IUserSessionReadStore sessions,
    ICurrentUser currentUser,
    IServiceProvider services
)
{
    // A session does not say which login started it, so the other ones end.
    public async Task<Result<RemoveLoginError>> RemoveOwnAsync(string loginId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(currentUser.UserId, CultureInfo.InvariantCulture, out var userId))
            return (RemoveLoginError)new LoginNotFoundError(loginId);

        var removed = await logins.RemoveAsync(userId, loginId, cancellationToken);
        if (removed.IsFailure)
            return (RemoveLoginError)removed.Error;

        await sessions.EndAsync(
            new EndedSessions(userId, IdentityAuditKeys.OwnSessionsEnded) { IsCurrentKept = true },
            cancellationToken);
        return new Success();
    }

    public async Task<Result<RemoveLoginError>> RemoveAsync(
        AppUserId userId,
        string loginId,
        CancellationToken cancellationToken)
    {
        var allowed = await Guard.CheckAsync(
            userId.Value,
            IdentityPermissions.UsersRemoveLogin,
            cancellationToken);
        if (allowed.IsFailure)
            return (RemoveLoginError)allowed.Error;

        var removed = await logins.RemoveAsync(userId.Value, loginId, cancellationToken);
        if (removed.IsFailure)
            return (RemoveLoginError)removed.Error;

        await sessions.EndAsync(
            new EndedSessions(userId.Value, IdentityAuditKeys.UserSessionsEnded),
            cancellationToken);
        await services.EndAccessAsync(userId, cancellationToken);
        return new Success();
    }

    // The logins of the one get the rights of both: the caller needs all of those.
    public async Task<Result<MergeUsersError>> MergeAsync(
        AppUserId survivingId,
        AppUserId mergedId,
        CancellationToken cancellationToken)
    {
        if (survivingId == mergedId)
            return (MergeUsersError)new MergeWithItselfError();

        foreach (var user in new[] { survivingId, mergedId })
        {
            var allowed = await Guard.CheckAsync(user.Value, IdentityPermissions.UsersMerge, cancellationToken);
            if (allowed.IsFailure)
                return (MergeUsersError)allowed.Error;

            if (currentUser.UserId == user.ToString())
                return (MergeUsersError)new MergeOwnAccountError();
        }

        var merged = await logins.MergeAsync(survivingId.Value, mergedId.Value, cancellationToken);
        return merged.IsFailure ? (MergeUsersError)merged.Error : new Success();
    }

    // Not there in an app with an account page only.
    private UserGuard Guard => services.GetRequiredService<UserGuard>();
}
