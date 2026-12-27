using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class LoginStore(
    IdentityModuleDbContext db,
    ManagedRoles settings,
    KnownRoles known,
    TimeProvider time,
    [FromKeyedServices(IdentityModuleTables.Schema)] IAuditRecorder audit,
    IServiceProvider services
) : ILoginStore,
    IAppUserMerger
{
    public async Task<Result<SaveLoginError>> RemoveAsync(
        Guid userId,
        string loginId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(row => row.Id == userId, cancellationToken);
        var logins = await LoginsOfAsync(userId, cancellationToken);
        var login = logins.Find(row => LoginId.Of(row.LoginProvider, row.ProviderKey) == loginId);
        if (user is null || login is null)
            return (SaveLoginError)new LoginNotFoundError(loginId);

        if (logins.Count == 1 && user.PasswordHash is null)
            return (SaveLoginError)new LastLoginError();

        db.UserLogins.Remove(login);
        Touch(user);   // of two logins removed at the same moment one stays
        return await TrySaveAsync(cancellationToken)
            ? new Success()
            : (SaveLoginError)new ConcurrencyConflictError();
    }

    async Task<bool> IAppUserMerger.MergeAsync(AppUserId surviving, AppUserId merged, CancellationToken ct) =>
        surviving != merged && (await MergeAsync(surviving.Value, merged.Value, ct)).IsSuccess;

    public async Task<Result<SaveMergeError>> MergeAsync(
        Guid survivingId,
        Guid mergedId,
        CancellationToken cancellationToken)
    {
        if (await FindAsync(survivingId, cancellationToken) is not { } surviving)
            return (SaveMergeError)new UserNotFoundError(survivingId);

        if (await FindAsync(mergedId, cancellationToken) is not { } merged)
            return (SaveMergeError)new UserNotFoundError(mergedId);

        if (!surviving.IsEnabled || !merged.IsEnabled)
            return (SaveMergeError)new MergeBlockedUserError(surviving.IsEnabled ? mergedId : survivingId);

        if (merged.PasswordHash is not null)
            return (SaveMergeError)new MergeLocalAccountError(mergedId);

        if (!await MoveRolesAsync(survivingId, mergedId, cancellationToken))
        {
            db.ChangeTracker.Clear();
            return (SaveMergeError)new TooManyRolesError(settings.MaxRolesPerUser);
        }

        await MoveLoginsAsync(surviving, mergedId, cancellationToken);
        await MoveSessionsAsync(survivingId, mergedId, cancellationToken);
        Retire(merged, surviving);
        audit.Record(
            IdentityAuditKeys.UsersMerged,
            new Dictionary<string, AuditValue> { ["merged"] = mergedId.ToString() },
            AuditCategory.Security,
            new AuditSubject(SecurityEventRecorder.UserEntityType, survivingId.ToString()));

        // The open sessions of the user that stays follow the roles.
        db.IsRoleRefresh = true;
        try
        {
            if (!await TrySaveAsync(cancellationToken))
                return (SaveMergeError)new ConcurrencyConflictError();
        }
        finally
        {
            db.IsRoleRefresh = false;
        }

        await services.EndAccessAsync(AppUserId.From(mergedId), cancellationToken);
        return new Success();
    }

    private Task<IdentityModuleUser?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(row => row.Id == id && row.MergedIntoId == null, cancellationToken);

    private Task<List<IdentityUserLogin<Guid>>> LoginsOfAsync(Guid userId, CancellationToken cancellationToken) =>
        db.UserLogins.Where(row => row.UserId == userId).ToListAsync(cancellationToken);

    // False: more roles on one level than a user can have.
    private async Task<bool> MoveRolesAsync(Guid survivingId, Guid mergedId, CancellationToken cancellationToken)
    {
        var rows = await db.AppUserRoles
            .Where(row => row.UserId == survivingId || row.UserId == mergedId)
            .ToListAsync(cancellationToken);
        var moved = rows.Where(row => row.UserId == mergedId).ToList();
        var stays = rows.Where(row => row.UserId == survivingId).ToList();
        var added = moved
            // Roles from outside the app: the next sign-in gives them again.
            .Where(row => row.UnitId is not null || !known.HasExternalRoles)
            .Where(row => !stays.Exists(own => own.Role == row.Role && own.UnitId == row.UnitId))
            .Select(row => new AppUserRoleRow { UserId = survivingId, Role = row.Role, UnitId = row.UnitId })
            .ToList();
        db.AppUserRoles.RemoveRange(moved);
        db.AppUserRoles.AddRange(added);
        return added.Count == 0 || stays.Concat(added)
            .GroupBy(row => row.UnitId is null)
            .All(level => level.Count() <= settings.MaxRolesPerUser);
    }

    private async Task MoveLoginsAsync(
        IdentityModuleUser surviving,
        Guid mergedId,
        CancellationToken cancellationToken)
    {
        foreach (var row in await LoginsOfAsync(mergedId, cancellationToken))
        {
            var login = new UserLoginInfo(row.LoginProvider, row.ProviderKey, row.ProviderDisplayName);
            // With users per tenant the user is part of the key, which cannot change.
            if (db is PerTenantIdentityModuleDbContext)
            {
                db.UserLogins.Remove(row);
                db.UserLogins.Add(IdentityAppUserStore.ToRow(AppUserId.From(surviving.Id), login));
            }
            else
            {
                row.UserId = surviving.Id;
            }

            await services.StageLoginNoticeAsync(surviving, login);
        }
    }

    // The history goes along; the sessions end, for they carry the id of the user that goes.
    private async Task MoveSessionsAsync(Guid survivingId, Guid mergedId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        foreach (var row in await db.UserSessions.Where(row => row.UserId == mergedId).ToListAsync(cancellationToken))
        {
            row.EndedAt ??= now;
            db.Entry(row).Property(session => session.UserId).CurrentValue = survivingId;
        }
    }

    // Its name stays for what it did: records keep the old id.
    private static void Retire(IdentityModuleUser merged, IdentityModuleUser surviving)
    {
        if (surviving.Email is null)
        {
            surviving.Email = merged.Email;
            surviving.NormalizedEmail = merged.NormalizedEmail;
            surviving.EmailConfirmed = merged.EmailConfirmed;
            surviving.IsEmailFromProvider = merged.IsEmailFromProvider;
        }

        merged.Email = null;
        merged.NormalizedEmail = null;
        merged.EmailConfirmed = false;
        merged.IsEnabled = false;
        merged.MergedIntoId = surviving.Id;
        Touch(merged);
        Touch(surviving);
    }

    private static void Touch(IdentityModuleUser user) => user.ConcurrencyStamp = Guid.NewGuid().ToString();

    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception is DbUpdateConcurrencyException || IdentityAppUserStore.IsDuplicate(exception))
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}

internal static class LoginNotices
{
    // The caller saves: no login without its mail.
    public static async Task StageLoginNoticeAsync(
        this IServiceProvider services,
        IdentityModuleUser user,
        UserLoginInfo login)
    {
        if (user.Email is not { } email)
            return;

        foreach (var notice in services.GetServices<ILoginNotice>())
            await notice.StageAsync(user.Id, user.DisplayName, email, login);
    }
}
