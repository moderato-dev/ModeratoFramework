using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

// Throws: a write without a unit or for another unit is a bug, not a business error.
internal sealed class UnitWriteGuard : SaveChangesInterceptor
{
    public static readonly UnitWriteGuard Instance = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Guard(eventData.Context);
        ArchivedUnitGuard.Check(eventData.Context);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Guard(eventData.Context);
        await ArchivedUnitGuard.CheckAsync(eventData.Context, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private static void Guard(DbContext? context)
    {
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            var stored = entry.Metadata.GetRootType().StoredUnits();
            if (stored.Count > 0)
                Guard(entry, stored, ((IUnitIsolatedDbContext)context).UnitIsolation);
        }
    }

    // Only the own unit of an existing row is compared: a unit can have moved below another one since.
    private static void Guard(EntityEntry entry, IReadOnlyList<Type> stored, UnitIsolation isolation)
    {
        if (entry.State == EntityState.Added)
        {
            foreach (var unitType in stored)
                Stamp(entry, unitType, isolation.Required(unitType));

            return;
        }

        foreach (var unitType in stored)
        {
            var key = entry.Property(UnitOwnership.KeyOf(unitType));
            if (entry.State == EntityState.Modified && !Equals(key.OriginalValue, key.CurrentValue))
            {
                throw new InvalidOperationException(
                    $"A {entry.Metadata.DisplayName()} row cannot move from {unitType.Name} '{key.OriginalValue}' to "
                    + $"'{key.CurrentValue}'.");
            }
        }

        var own = entry.Property(UnitOwnership.KeyOf(stored[0])).OriginalValue;
        if (!Equals(own, isolation.Required(stored[0])))
            throw OtherUnit(entry, stored[0], own);
    }

    private static void Stamp(EntityEntry entry, Type unitType, UnitId current)
    {
        var key = entry.Property(UnitOwnership.KeyOf(unitType));
        if (key.CurrentValue is UnitId assigned && assigned != default && assigned != current)
            throw OtherUnit(entry, unitType, assigned);

        key.CurrentValue = current;
    }

    private static InvalidOperationException OtherUnit(EntityEntry entry, Type unitType, object? unit) =>
        new($"A {entry.Metadata.DisplayName()} row of {unitType.Name} '{unit}' is saved in the scope of another "
            + $"{unitType.Name}. Load rows through this DbContext; never attach rows of another unit.");
}
