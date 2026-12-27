using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moderato.Messaging;

namespace Moderato.EntityFrameworkCore.Outbox;

// Saved rows are detached: a later save of the same DbContext must not count them twice.
internal sealed class OutboxSaveChangesInterceptor(
    IOutboxSignal signal
) : ISaveChangesInterceptor,
    IDbTransactionInterceptor
{
    private readonly ConditionalWeakTable<DbContext, object> _awaitingCommit = [];

    public int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        AfterSave(eventData.Context);
        return result;
    }

    public ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        AfterSave(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) =>
        AfterCommit(eventData.Context);

    public Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        AfterCommit(eventData.Context);
        return Task.CompletedTask;
    }

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) =>
        Forget(eventData.Context);

    public Task TransactionRolledBackAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Forget(eventData.Context);
        return Task.CompletedTask;
    }

    private void AfterSave(DbContext? context)
    {
        if (context is null || !DetachSavedRows(context))
            return;

        if (context.Database.CurrentTransaction is not null)
            _awaitingCommit.AddOrUpdate(context, this);
        else if (Transaction.Current is { } ambient)
            ambient.TransactionCompleted += NotifyWhenCommitted;
        else
            signal.Notify();
    }

    private void NotifyWhenCommitted(object? sender, TransactionEventArgs completed)
    {
        if (completed.Transaction?.TransactionInformation.Status == TransactionStatus.Committed)
            signal.Notify();
    }

    private void AfterCommit(DbContext? context)
    {
        if (context is not null && _awaitingCommit.Remove(context))
            signal.Notify();
    }

    private void Forget(DbContext? context)
    {
        if (context is not null)
            _awaitingCommit.Remove(context);
    }

    private static bool DetachSavedRows(DbContext context)
    {
        var tracker = context.ChangeTracker;
        var isDetecting = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            var saved = tracker.Entries<OutboxMessageRow>().Where(e => e.State == EntityState.Unchanged).ToList();
            foreach (var entry in saved)
                entry.State = EntityState.Detached;
            return saved.Count > 0;
        }
        finally
        {
            tracker.AutoDetectChangesEnabled = isDetecting;
        }
    }
}
