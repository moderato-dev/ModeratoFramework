using Moderato.Auditing.Abstractions;
using System.Globalization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Application;

// The sign-ins of the signed-in user: never an ID of the request.
internal sealed class ManageOwnSessions(
    IUserSessionReadStore sessions,
    ICurrentUser currentUser,
    IAuditScopeFactory audits
)
{
    private Guid UserId =>
        Guid.TryParse(currentUser.UserId, CultureInfo.InvariantCulture, out var id) ? id : default;

    public Task<PagedResult<UserSessionItem>> ListAsync(
        bool? isOpen,
        PageRequest page,
        CancellationToken cancellationToken) =>
        sessions.ListAsync(UserId, isOpen, page, cancellationToken);

    public async Task EndAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        using var audit = audits.Begin(IdentityAuditKeys.OwnSessionEnded);

        await sessions.EndAsync(
            new EndedSessions(UserId, IdentityAuditKeys.OwnSessionEnded) { SessionId = sessionId },
            cancellationToken);
    }

    public async Task EndAllAsync(bool isCurrentKept, CancellationToken cancellationToken)
    {
        using var audit = audits.Begin(IdentityAuditKeys.OwnSessionsEnded);

        await sessions.EndAsync(
            new EndedSessions(UserId, IdentityAuditKeys.OwnSessionsEnded) { IsCurrentKept = isCurrentKept },
            cancellationToken);
    }
}
