using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class RoleAssignmentStore(
    IdentityModuleDbContext db,
    ManagedRoles settings,
    KnownRoles known
) : IRoleAssignmentStore
{
    private const int MaxAttempts = 20;

    public async Task<IReadOnlyList<(string Role, Guid? UnitId)>?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(user => user.Id == userId && user.MergedIntoId == null, cancellationToken))
            return null;

        var rows = await db.RolesGiven(known).Where(row => row.UserId == userId).ToListAsync(cancellationToken);
        return [.. rows.Select(row => (row.Role, row.UnitId))];
    }

    public Task<Result<SaveAssignmentError>> AssignAsync(
        Guid userId,
        string role,
        Guid? unitId,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            userId,
            unitId,
            async rows =>
            {
                if (rows.Any(row => row.Role == role && row.UnitId == unitId))
                    return new Success();

                if (rows.Count >= settings.MaxRolesPerUser)
                    return (SaveAssignmentError)new TooManyRolesError(settings.MaxRolesPerUser);

                db.AppUserRoles.Add(new AppUserRoleRow { UserId = userId, Role = role, UnitId = unitId });
                // The tenant has an admin now: the address of the named one is no longer needed.
                if (unitId is null && role == settings.TenantAdminRole
                    && db is PerTenantIdentityModuleDbContext perTenant)
                {
                    perTenant.NamedTenantAdmins.RemoveRange(
                        await perTenant.NamedTenantAdmins.ToListAsync(cancellationToken));
                }

                return new Success();
            },
            cancellationToken);

    public Task<Result<SaveAssignmentError>> RemoveAsync(
        Guid userId,
        string role,
        Guid? unitId,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            userId,
            unitId,
            rows =>
            {
                db.AppUserRoles.RemoveRange(rows.Where(row => row.Role == role && row.UnitId == unitId));
                return Task.FromResult<Result<SaveAssignmentError>>(new Success());
            },
            cancellationToken);

    // As IdentityAppUserStore: the concurrency stamp of the user decides who is first, the other one looks again.
    private async Task<Result<SaveAssignmentError>> ChangeAsync(
        Guid userId,
        Guid? unitId,
        Func<List<AppUserRoleRow>, Task<Result<SaveAssignmentError>>> change,
        CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (await db.Users.SingleOrDefaultAsync(
                    row => row.Id == userId && row.MergedIntoId == null,
                    ct) is not { } user)
                    return (SaveAssignmentError)new UserNotFoundError(userId);

                // The limit counts per level: all units together, or the tenant.
                var rows = await db.AppUserRoles
                    .Where(row => row.UserId == userId && (row.UnitId == null) == (unitId == null))
                    .ToListAsync(ct);
                var changed = await change(rows);
                if (changed.IsFailure || !db.ChangeTracker.HasChanges())
                    return changed;

                user.ConcurrencyStamp = Guid.NewGuid().ToString();
                await db.SaveChangesAsync(ct);
                return new Success();
            }
            catch (LastTenantAdminException)
            {
                db.ChangeTracker.Clear();
                return (SaveAssignmentError)new LastTenantAdminError();
            }
            catch (DbUpdateException exception)
                when (attempt < MaxAttempts && (exception is DbUpdateConcurrencyException
                    || exception.InnerException is SqlException { Number: 2601 or 2627 }))
            {
                db.ChangeTracker.Clear();
            }
        }
    }
}
