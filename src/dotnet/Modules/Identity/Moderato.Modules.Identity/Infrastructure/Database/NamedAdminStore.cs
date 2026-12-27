using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.Modules.Identity.Application;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class NamedAdminStore(
    PerTenantIdentityModuleDbContext db,
    ManagedRoles settings
) : INamedAdminStore
{
    public Task<string?> FindEmailAsync(CancellationToken cancellationToken) => db.NamedTenantAdmins
        .Where(_ => !db.Users.Any(user => user.IsEnabled && db.AppUserRoles.Any(
            row => row.UserId == user.Id && row.UnitId == null && row.Role == settings.TenantAdminRole)))
        .Select(named => named.Email)
        .SingleOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(string email, CancellationToken cancellationToken)
    {
        try
        {
            await SaveOnceAsync(email, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception is DbUpdateConcurrencyException
                || exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Somebody named one at the same moment: the last one counts.
            db.ChangeTracker.Clear();
            await SaveOnceAsync(email, cancellationToken);
        }
    }

    private async Task SaveOnceAsync(string email, CancellationToken cancellationToken)
    {
        if (await db.NamedTenantAdmins.SingleOrDefaultAsync(cancellationToken) is { } named)
            named.Email = email;
        else
            db.NamedTenantAdmins.Add(new NamedTenantAdmin { Email = email });

        await db.SaveChangesAsync(cancellationToken);
    }
}
