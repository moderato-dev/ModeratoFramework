using Moderato.Auditing.Abstractions;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

// Who has the logins has the account: a person decides, never an AI client.
[OnlyInApp]
internal sealed class ManageLogins(
    ILoginStore logins,
    IUserSessionReadStore sessions,
    ICurrentUser currentUser,
    IServiceProvider services,
    IAuditScopeFactory audits
)
{
    // A session does not say which login started it, so the other ones end.
    public async Task<Result<RemoveLoginError>> RemoveOwnAsync(string loginId, CancellationToken cancellationToken)
    {
        using var audit = audits.Begin(IdentityAuditKeys.LoginRemoved);

        if (!Guid.TryParse(currentUser.UserId, CultureInfo.InvariantCulture, out var userId))
            return new LoginNotFoundError(loginId);

        var removed = await logins.RemoveAsync(userId, loginId, cancellationToken);
        if (removed.IsFailure)
            return removed.Failure;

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
        using var audit = audits.Begin(IdentityAuditKeys.LoginRemoved);

        var allowed = await Guard.CheckAsync(
            userId.Value,
            IdentityPermissions.UsersRemoveLogin,
            cancellationToken);
        if (allowed.IsFailure)
            return allowed.Failure;

        var removed = await logins.RemoveAsync(userId.Value, loginId, cancellationToken);
        if (removed.IsFailure)
            return removed.Failure;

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
        using var audit = audits.Begin(IdentityAuditKeys.UsersMerged);

        if (survivingId == mergedId)
            return new MergeWithItselfError();

        foreach (var user in new[] { survivingId, mergedId })
        {
            var allowed = await Guard.CheckAsync(user.Value, IdentityPermissions.UsersMerge, cancellationToken);
            if (allowed.IsFailure)
                return allowed.Failure;

            if (currentUser.UserId == user.ToString())
                return new MergeOwnAccountError();
        }

        var merged = await logins.MergeAsync(survivingId.Value, mergedId.Value, cancellationToken);
        return merged.IsFailure ? merged.Failure : new Success();
    }

    // Not there in an app with an account page only.
    private UserGuard Guard => services.GetRequiredService<UserGuard>();
}
