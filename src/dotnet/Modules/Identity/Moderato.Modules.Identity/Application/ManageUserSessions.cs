using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ManageUserSessions(
    IUserStore users,
    IUserSessionReadStore sessions,
    UserReach reach,
    IAuditScopeFactory audits
)
{
    public async Task<Result<PagedResult<UserSessionItem>, UserNotFoundError>> ListAsync(
        AppUserId userId,
        bool? isOpen,
        PageRequest page,
        CancellationToken cancellationToken) =>
        await ExistsAsync(userId.Value, IdentityPermissions.SessionsRead, cancellationToken)
            ? await sessions.ListAsync(userId.Value, isOpen, page, cancellationToken)
            : new UserNotFoundError(userId.Value);

    // One session, or null: all of them. One that has ended already is no error.
    public async Task<Result<UserNotFoundError>> EndAsync(
        AppUserId userId,
        Guid? sessionId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin(
            sessionId is null ? IdentityAuditKeys.UserSessionsEnded : IdentityAuditKeys.UserSessionEnded);

        if (!await ExistsAsync(userId.Value, IdentityPermissions.SessionsEnd, cancellationToken))
            return new UserNotFoundError(userId.Value);

        await sessions.EndAsync(
            new EndedSessions(
                userId.Value,
                sessionId is null ? IdentityAuditKeys.UserSessionsEnded : IdentityAuditKeys.UserSessionEnded)
            {
                SessionId = sessionId,
            },
            cancellationToken);
        return new Success();
    }

    private async Task<bool> ExistsAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        await users.IsEnabledAsync(userId, cancellationToken) is not null
        && await reach.ContainsAsync(userId, permission, cancellationToken);
}
