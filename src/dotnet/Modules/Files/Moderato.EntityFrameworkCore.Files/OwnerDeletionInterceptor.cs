using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

// Deleting an owner and the message that deletes its files are one save.
internal sealed class OwnerDeletionInterceptor<TDbContext>(
    FilesUse use,
    IServiceProvider scope
) : SaveChangesInterceptor
    where TDbContext : DbContext
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        RemoveFilesOfDeletedOwners(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        RemoveFilesOfDeletedOwners(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void RemoveFilesOfDeletedOwners(DbContext? context)
    {
        if (context is null)
            return;

        var deleted = context.ChangeTracker.Entries()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => use.Owners.TryGetValue(entry.Metadata.ClrType, out var owner)
                && owner.OnDelete is OwnerDeletion.DeleteFiles
                    ? owner.OwnerOf(entry.Entity)
                    : null)
            .OfType<Moderato.Files.Abstractions.FileOwner>()
            .ToList();
        if (deleted.Count == 0)
            return;

        if (!ReferenceEquals(scope.GetService<TDbContext>(), context))
        {
            throw new InvalidOperationException(
                $"Module '{use.Module}' deletes files through its outbox, which uses the {typeof(TDbContext).Name} of "
                + "the DI scope. Delete a file owner through that instance, not one from a factory or 'new'.");
        }

        var outbox = scope.GetRequiredKeyedService<IOutbox>(use.Module);
        foreach (var owner in deleted)
            ModuleFiles<TDbContext>.Publish(outbox, owner, fileId: null);
    }
}
