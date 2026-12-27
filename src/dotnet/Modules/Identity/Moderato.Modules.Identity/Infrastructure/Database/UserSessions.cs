using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Identity.Infrastructure.Database;

// In a scope of its own: the session is read before the request has its tenant. Its ID is random and unique over all
// tenants, hence the queries without the tenant filter.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UserSessions(
    IServiceScopeFactory scopes,
    TimeProvider time
) : IUserSessions
{
    // Not every request writes: the time of the last one is some minutes exact.
    public static readonly TimeSpan SeenInterval = TimeSpan.FromMinutes(5);

    private const int MaxEnded = 100;

    public async Task<bool> StartAsync(NewUserSession session, CancellationToken ct)
    {
        if (!TryParse(session.UserId, out var userId))
            return false;

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (session.TenantId is { } tenantId && services.GetService<TenantContextAccessor>() is { } accessor)
        {
            if (await services.GetRequiredService<ITenantCatalog>().FindAsync(tenantId, ct) is not { } tenant)
                return false;

            accessor.Set(tenant);
        }

        var db = services.GetRequiredService<IdentityModuleDbContext>();
        var stamp = await db.Users.Where(user => user.Id == userId)
            .Select(user => (Guid?)EF.Property<Guid>(user, IdentityModuleTables.SessionStampColumn))
            .SingleOrDefaultAsync(ct);
        if (stamp is null)
            return false;   // a sign-in without an app user

        var now = time.GetUtcNow();
        db.UserSessions.Add(new UserSessionRow
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            SessionId = session.SessionId,
            UserStamp = stamp.Value,
            Scheme = session.Scheme,
            UserAgent = session.UserAgent,
            IpAddress = session.IpAddress,
            SignedInAt = now,
            LastSeenAt = now,
            ExpiresAt = session.ExpiresAt,
        });
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> ContinueAsync(string sessionId, DateTimeOffset expiresAt, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
        var session = await db.UserSessions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.SessionId == sessionId && row.EndedAt == null)
            .Join(
                db.Users.IgnoreQueryFilters().Where(user => user.IsEnabled),
                row => new { Id = row.UserId, Stamp = row.UserStamp },
                user => new { user.Id, Stamp = EF.Property<Guid>(user, IdentityModuleTables.SessionStampColumn) },
                (row, _) => new { row.Id, row.LastSeenAt, row.ExpiresAt })
            .SingleOrDefaultAsync(ct);
        if (session is null)
            return false;

        // A short idle time moves less than the interval: then every request writes the new end.
        var now = time.GetUtcNow();
        if (now - session.LastSeenAt >= SeenInterval || session.ExpiresAt - now < SeenInterval)
            await db.UserSessions.IgnoreQueryFilters().Where(row => row.Id == session.Id).ExecuteUpdateAsync(
                row => row.SetProperty(r => r.LastSeenAt, now).SetProperty(r => r.ExpiresAt, expiresAt),
                ct);

        return true;
    }

    public async Task EndAsync(IReadOnlyCollection<string> sessionIds, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var now = time.GetUtcNow();
        await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().UserSessions.IgnoreQueryFilters()
            .Where(row => sessionIds.Contains(row.SessionId) && row.EndedAt == null)
            .ExecuteUpdateAsync(row => row.SetProperty(r => r.EndedAt, now), ct);
    }

    public async Task<IReadOnlyList<UserSession>> ListAsync(string userId, CancellationToken ct)
    {
        if (!TryParse(userId, out var id))
            return [];

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
        var rows = db.UserSessions.IgnoreQueryFilters().AsNoTracking().Where(row => row.UserId == id);
        var users = db.Users.IgnoreQueryFilters();
        var now = time.GetUtcNow();
        var open = await rows.WhereOpen(users, now).ToListAsync(ct);
        var ids = open.Select(row => row.Id).ToList();
        var ended = await rows.Where(row => !ids.Contains(row.Id))
            .OrderByDescending(row => row.SignedInAt)
            .Take(MaxEnded)
            .ToListAsync(ct);
        return
        [
            .. open.Select(row => ToSession(row, isOpen: true))
                .Concat(ended.Select(row => ToSession(row, isOpen: false)))
                .OrderByDescending(session => session.SignedInAt),
        ];
    }

    private static bool TryParse(string userId, out Guid id)
    {
        var isGuid = AppUserId.TryParse(userId, CultureInfo.InvariantCulture, out var user);
        id = isGuid ? user.Value : Guid.Empty;
        return isGuid;
    }

    private static UserSession ToSession(UserSessionRow row, bool isOpen) => new(
        row.Id,
        row.SessionId,
        row.Scheme,
        row.SignedInAt,
        row.LastSeenAt,
        isOpen)
    {
        UserAgent = row.UserAgent,
        IpAddress = row.IpAddress,
    };
}

internal static class UserSessionQueries
{
    public static IQueryable<UserSessionRow> WhereOpen(
        this IQueryable<UserSessionRow> sessions,
        IQueryable<IdentityModuleUser> users,
        DateTimeOffset now) =>
        sessions.Where(row => row.EndedAt == null && row.ExpiresAt > now && users.Any(user => user.Id == row.UserId
            && user.IsEnabled
            && EF.Property<Guid>(user, IdentityModuleTables.SessionStampColumn) == row.UserStamp));
}
