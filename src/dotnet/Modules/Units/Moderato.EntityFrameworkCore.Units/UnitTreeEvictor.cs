using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

// After a save the change tracker no longer knows what changed: the DbContexts that save units are remembered.
internal sealed class UnitTreeEvictor : SaveChangesInterceptor
{
    public static readonly UnitTreeEvictor Instance = new();

    private readonly ConditionalWeakTable<DbContext, object> _savingUnits = [];

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        Remember(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Remember(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Evict(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        Evict(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Remember(DbContext? context)
    {
        if (context is not null && context.ChangeTracker.Entries<Unit>().Any(
            entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            _savingUnits.AddOrUpdate(context, context.ContextId);
        }
    }

    private void Evict(DbContext? context)
    {
        if (context is null || !_savingUnits.Remove(context))
            return;

        context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.ApplicationServiceProvider?
            .GetService<UnitTreeCache>()?.Evict();
    }
}
