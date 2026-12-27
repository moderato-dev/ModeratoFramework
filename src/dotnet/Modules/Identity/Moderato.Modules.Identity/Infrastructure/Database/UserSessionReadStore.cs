using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UserSessionReadStore(
    IdentityModuleDbContext db,
    ICurrentOrigin origin,
    [FromKeyedServices(IdentityModuleTables.Schema)] IAuditRecorder audit,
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
        var current = origin.Origin.SessionId;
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
                    IsCurrent = row.SessionId == current,
                    UserAgent = row.UserAgent,
                    IpAddress = row.IpAddress,
                },
                cancellationToken);
    }

    // Tracked, not ExecuteUpdate: the end and its audit record are saved together.
    public async Task EndAsync(EndedSessions ended, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var current = origin.Origin.SessionId;
        var rows = await db.UserSessions.WhereOpen(db.Users, now)
            .Where(row => row.UserId == ended.UserId)
            .WhereIf(ended.SessionId is not null, row => row.Id == ended.SessionId)
            .WhereIf(ended.IsCurrentKept, row => row.SessionId != current)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return;

        foreach (var row in rows)
            row.EndedAt = now;
        audit.Record(
            ended.AuditKey,
            new Dictionary<string, AuditValue> { ["count"] = rows.Count },
            AuditCategory.Security,
            new AuditSubject(SecurityEventRecorder.UserEntityType, ended.UserId.ToString()));
        await db.SaveChangesAsync(cancellationToken);
    }
}
