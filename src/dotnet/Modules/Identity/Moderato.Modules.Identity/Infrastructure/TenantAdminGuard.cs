using Moderato.Modules.Identity.Infrastructure.Database;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1032",
    Justification = "Internal, thrown in one place.")]
internal sealed class LastTenantAdminException() : InvalidOperationException(
    "This change would leave the tenant without a tenant admin: make somebody else tenant admin first.");

// A tenant keeps at least one enabled admin, also when two admins take the role from each other at the same moment.
internal static class TenantAdminGuard
{
    public static IReadOnlyCollection<Guid> Leaving(ChangeTracker tracker, string adminRole)
    {
        tracker.DetectChanges();
        var withoutRole = tracker.Entries<AppUserRoleRow>()
            .Where(row => row.State == EntityState.Deleted)
            .Select(row => row.Entity)
            .Where(row => row.UnitId is null && row.Role == adminRole)
            .Select(row => row.UserId);
        var withoutAccess = tracker.Entries<IdentityModuleUser>()
            .Where(user => user.State == EntityState.Deleted
                || (user.State == EntityState.Modified && !user.Entity.IsEnabled
                    && user.Property(u => u.IsEnabled).IsModified))
            .Select(user => user.Entity.Id);
        var leaving = withoutRole.Concat(withoutAccess).ToHashSet();
        // Merging two users: the role goes to the one that stays, in the same save.
        var isReplaced = leaving.Count > 0 && tracker.Entries<AppUserRoleRow>()
            .Where(row => row.State == EntityState.Added && row.Entity.UnitId is null && row.Entity.Role == adminRole)
            .Any(row => tracker.Entries<IdentityModuleUser>().Any(
                user => user.Entity.Id == row.Entity.UserId && user.Entity.IsEnabled));
        return isReplaced ? [] : leaving;
    }

    public static async Task<int> SaveAsync(
        IdentityModuleDbContext db,
        Guid tenantId,
        string adminRole,
        IReadOnlyCollection<Guid> leaving,
        Func<CancellationToken, Task<int>> save,
        CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null || Transaction.Current is not null)
        {
            await CheckAsync(db, tenantId, adminRole, leaving, cancellationToken);
            return await save(cancellationToken);
        }

        // EnableRetryOnFailure may repeat the lock and the count, never the save: the tracker has accepted it by then.
        // So the strategy gets the save as a task, and its failure surfaces here.
        return await await db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(token);
                await CheckAsync(db, tenantId, adminRole, leaving, token);
                var saving = SaveAndCommitAsync(db, transaction, save, token);
                await ((Task)saving).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                return saving;
            },
            cancellationToken);
    }

    private static async Task<int> SaveAndCommitAsync(
        IdentityModuleDbContext db,
        IDbContextTransaction transaction,
        Func<CancellationToken, Task<int>> save,
        CancellationToken cancellationToken)
    {
        var saved = await save(cancellationToken);
        try
        {
            await transaction.CommitAsync(cancellationToken);
            return saved;
        }
        catch
        {
            // What was not committed must not look saved to the rest of this scope.
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private static async Task CheckAsync(
        IdentityModuleDbContext db,
        Guid tenantId,
        string adminRole,
        IReadOnlyCollection<Guid> leaving,
        CancellationToken cancellationToken)
    {
        // One such change per tenant at a time: the next one counts after this one committed.
        await db.Database.ExecuteSqlAsync(
            $"""
            DECLARE @granted int;
            EXEC @granted = sp_getapplock @Resource = {$"identity.tenant-admins.{tenantId}"}, @LockMode = 'Exclusive', @LockTimeout = 10000;
            IF @granted < 0 THROW 50000, 'The tenant admins of this tenant are being changed; try again.', 1;
            """,
            cancellationToken);
        var admins = await db.Users
            .Where(user => user.IsEnabled
                && db.AppUserRoles.Any(row => row.UserId == user.Id && row.UnitId == null && row.Role == adminRole))
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);
        if (admins.Count > 0 && admins.All(leaving.Contains))
            throw new LastTenantAdminException();
    }
}
