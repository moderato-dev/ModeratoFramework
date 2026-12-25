using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UserSessionReadStore(
    IdentityModuleDbContext db,
    TimeProvider time
) : IUserSessionReadStore
{
    public Task<PagedResult<UserSessionItem>> ListAsync(
        Guid userId,
        bool? isOpen,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var open = db.UserSessions.WhereOpen(db.Users, time.GetUtcNow());
        return db.UserSessions.AsNoTracking()
            .Where(row => row.UserId == userId)
            .WhereIf(isOpen is not null, row => open.Any(other => other.Id == row.Id) == isOpen)
            .OrderByDescending(row => row.SignedInAt)
            .ThenByDescending(row => row.Id)
            .ToPagedResultAsync(
                page,
                row => new UserSessionItem
                {
                    UserSessionId = row.Id,
                    Scheme = row.Scheme,
                    SignedInAt = row.SignedInAt,
                    LastSeenAt = row.LastSeenAt,
                    IsOpen = open.Any(other => other.Id == row.Id),
                    UserAgent = row.UserAgent,
                    IpAddress = row.IpAddress,
                },
                cancellationToken);
    }

    public Task EndAsync(Guid userId, Guid? sessionId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return db.UserSessions
            .Where(row => row.UserId == userId && row.EndedAt == null)
            .WhereIf(sessionId is not null, row => row.Id == sessionId)
            .ExecuteUpdateAsync(row => row.SetProperty(r => r.EndedAt, now), cancellationToken);
    }
}
