using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class RoleStore(
    IdentityModuleDbContext db,
    StoredRoles storedRoles,
    ManagedRoles settings
) : IRoleStore
{
    private static readonly SaveErrors<Role, SaveRoleError> Errors =
        new SaveErrors<Role, SaveRoleError>(conflict => conflict)
            .OnUniqueIndex(IdentityModuleTables.RoleNameIndex, role => new RoleNameTakenError(role.Name!))
            .OnUniqueIndex(IdentityModuleTables.RoleKeyIndex, _ => new ConcurrencyConflictError());

    public async Task<IReadOnlyList<Role>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.ManagedRoles.AsNoTracking().ToListAsync(cancellationToken);

    public Task<Role?> FindAsync(string key, CancellationToken cancellationToken) =>
        db.ManagedRoles.SingleOrDefaultAsync(role => role.Key == key, cancellationToken);

    public async Task<IReadOnlyDictionary<string, int>> CountUsersAsync(CancellationToken cancellationToken) =>
        await db.AppUserRoles.GroupBy(row => row.Role)
            .Select(role => new { role.Key, Users = role.Select(row => row.UserId).Distinct().Count() })
            .ToDictionaryAsync(role => role.Key, role => role.Users, StringComparer.Ordinal, cancellationToken);

    public Task<int> CountUsersWithoutAsync(string key, CancellationToken cancellationToken) =>
        Without(key).CountAsync(cancellationToken);

    public async Task<Result<SaveRoleError>> SaveAsync(Role role, CancellationToken cancellationToken)
    {
        try
        {
            var saved = await db.SaveAggregateAsync(role, Errors, cancellationToken);
            if (saved.IsFailure)
                db.ChangeTracker.Clear();
            return saved;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Somebody gave one of the users this role at the same moment.
            db.ChangeTracker.Clear();
            return (SaveRoleError)new ConcurrencyConflictError();
        }
        finally
        {
            storedRoles.Evict();
        }
    }

    public async Task<Result<SaveRoleError>> SaveForEveryUserAsync(
        Role role,
        int confirmedUsers,
        CancellationToken cancellationToken)
    {
        var users = await Without(role.Key).ToListAsync(cancellationToken);
        if (users.Count != confirmedUsers)
            return (SaveRoleError)new DefaultRoleUsersChangedError(users.Count);

        if (await Without(role.Key).AnyAsync(
            user => db.AppUserRoles.Count(row => row.UserId == user.Id && row.UnitId == null)
                >= settings.MaxRolesPerUser,
            cancellationToken))
        {
            return (SaveRoleError)new TooManyRolesError(settings.MaxRolesPerUser);
        }

        // Tracked: the event of a user lists all roles.
        await db.AppUserRoles
            .Where(row => row.UnitId == null && Without(role.Key).Any(user => user.Id == row.UserId))
            .LoadAsync(cancellationToken);
        foreach (var user in users)
        {
            Touch(user);
            db.AppUserRoles.Add(new AppUserRoleRow { UserId = user.Id, Role = role.Key });
        }

        return await SaveAsync(role, cancellationToken);
    }

    public async Task<Result<SaveRoleError>> DeleteAsync(Role role, CancellationToken cancellationToken)
    {
        var users = await db.Users
            .Where(user => db.AppUserRoles.Any(row => row.UserId == user.Id && row.Role == role.Key))
            .ToListAsync(cancellationToken);
        await db.AppUserRoles
            .Where(row => db.AppUserRoles.Any(other => other.UserId == row.UserId && other.Role == role.Key))
            .LoadAsync(cancellationToken);
        users.ForEach(Touch);
        db.AppUserRoles.RemoveRange(db.AppUserRoles.Local.Where(row => row.Role == role.Key).ToList());
        db.ManagedRoles.Remove(role);
        return await SaveAsync(role, cancellationToken);
    }

    private IQueryable<IdentityModuleUser> Without(string key) =>
        db.Users.Where(user => user.MergedIntoId == null && !db.AppUserRoles.Any(
            row => row.UserId == user.Id && row.Role == key && row.UnitId == null));

    // A change of the same user's roles at the same moment then fails instead of publishing an incomplete list.
    private static void Touch(IdentityModuleUser user) => user.ConcurrencyStamp = Guid.NewGuid().ToString();
}
