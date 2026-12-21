using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.MultiTenancy;

/// <summary>
/// Before every save: stamps the scope's tenant on added tenant-owned rows and refuses (throws: a bug, not a business
/// error) writes in host scope, for another or an unknown tenant, or that move a row to another tenant.
/// </summary>
internal sealed class TenantWriteGuard : SaveChangesInterceptor
{
    public static readonly TenantWriteGuard Instance = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Guard(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Guard(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void Guard(DbContext? context)
    {
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && entry.Metadata
                .IsTenantOwned())
            {
                Guard(entry, IsolationOf(context));
            }
        }
    }

    private static TenantIsolation IsolationOf(DbContext context) =>
        (context as ITenantIsolatedDbContext)?.TenantIsolation
        ?? throw new InvalidOperationException(
            $"{context.GetType().Name} has tenant-owned rows but does not implement "
            + $"{nameof(ITenantIsolatedDbContext)}.");

    private static void Guard(EntityEntry entry, TenantIsolation isolation)
    {
        var tenant = entry.Property(TenantOwnership.TenantIdProperty);
        var original = TenantOf(tenant.OriginalValue);
        var assigned = TenantOf(tenant.CurrentValue);
        var row = entry.Metadata.DisplayName();

        if (entry.State == EntityState.Modified && original != assigned)
        {
            throw new InvalidOperationException($"A {row} row cannot move from tenant '{original}' to '{assigned}'.");
        }

        if (isolation.IsBypassed)
        {
            if (entry.State == EntityState.Added && assigned is null)
            {
                throw new InvalidOperationException(
                    $"An added {row} row needs an explicit tenant during host maintenance: set the "
                    + $"'{TenantOwnership.TenantIdProperty}' property.");
            }

            return;
        }

        var current = isolation.TenantId ?? throw new InvalidOperationException(
            $"A {row} row is {Verb(entry.State)} in host scope. Tenant-owned rows change in a tenant scope; "
            + "cross-tenant maintenance uses TenantIsolation.BypassForHostMaintenance(reason).");

        if (entry.State == EntityState.Added && assigned is null)
        {
            tenant.CurrentValue = current;
            return;
        }

        var owner = entry.State == EntityState.Added ? assigned : original;
        if (owner != current)
        {
            throw new InvalidOperationException(
                $"A {row} row of {(owner is null ? "an unknown tenant" : $"tenant '{owner}'")} is {Verb(entry.State)} "
                + $"in the scope of tenant '{current}'. Load rows through this DbContext; never attach rows of another "
                    + "tenant.");
        }
    }

    private static string Verb(EntityState state) => state switch
    {
        EntityState.Added => "added",
        EntityState.Modified => "modified",
        _ => "deleted",
    };

    private static TenantId? TenantOf(object? value) =>
        value is TenantId tenantId && tenantId != default ? tenantId : null;
}
