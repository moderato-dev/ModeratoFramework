using System.Runtime.CompilerServices;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.EntityFrameworkCore.Auditing;

// Rows whose keys the database generates are recorded after the insert, in a second save inside one transaction.
internal sealed class AuditSaveChangesInterceptor(
    string module,
    Type dbContextType,
    IReadOnlyDictionary<Type, AuditedEntity> entities,
    IServiceProvider scope
) : ISaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, SaveState> _states = [];

    public InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context && BeforeSave(context) is { } state && !IsInTransaction(context))
        {
            state.OwnTransaction = context.Database.BeginTransaction();
        }

        return result;
    }

    public async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context && BeforeSave(context) is { } state && !IsInTransaction(context))
        {
            state.OwnTransaction = await context.Database.BeginTransactionAsync(
                cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    public int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context is not { } context || TakeWaiting(context) is not { } state)
            return result;

        try
        {
            AddWaitingRecords(state);
            state.IsNested = true;
            try
            {
                context.SaveChanges();
            }
            finally
            {
                state.IsNested = false;
            }

            state.OwnTransaction?.Commit();
        }
        finally
        {
            End(context, state);
        }

        return result;
    }

    public async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } context || TakeWaiting(context) is not { } state)
            return result;

        try
        {
            AddWaitingRecords(state);
            state.IsNested = true;
            try
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                state.IsNested = false;
            }

            if (state.OwnTransaction is { } transaction)
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            End(context, state);
        }

        return result;
    }

    public void SaveChangesFailed(DbContextErrorEventData eventData) => Abandon(eventData.Context);

    public Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Abandon(eventData.Context);
        return Task.CompletedTask;
    }

    public void SaveChangesCanceled(DbContextEventData eventData) => Abandon(eventData.Context);

    public Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        Abandon(eventData.Context);
        return Task.CompletedTask;
    }

    // The caller's own, or the ambient one that spans the DbContexts of several modules (a tenant with its first data).
    private static bool IsInTransaction(DbContext context) =>
        context.Database.CurrentTransaction is not null || Transaction.Current is not null;

    private SaveState? BeforeSave(DbContext context)
    {
        if (_states.TryGetValue(context, out var current))
        {
            if (current.IsNested)
                return null;

            // EF Core does not report a save that an interceptor after this one stopped (e.g. the tenant write guard):
            // roll back its transaction and forget its records.
            End(context, current);
        }

        var tracker = context.ChangeTracker;
        tracker.DetectChanges();
        var entries = tracker.Entries().Where(
            e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        if (entries.Count == 0)
            return null;

        var time = scope.GetRequiredService<TimeProvider>();
        var now = time.GetUtcNow();
        var user = scope.GetService<ICurrentUser>();
        StampAuditColumns(entries, now, user?.UserId ?? user?.SystemActor);

        var policy = scope.GetRequiredService<IAuditPolicy>();
        var changes = new List<PendingAudit>();
        var tracked = tracker.Entries().ToList();
        var owned = new OwnedEntries(tracked);
        var ownersOfChanges = tracked.Where(e => e.State == EntityState.Unchanged && owned.HasChanges(e));
        foreach (var entry in entries.Concat(ownersOfChanges))
        {
            if (!entities.TryGetValue(entry.Metadata.ClrType, out var entity))
                continue;

            var level = policy.GetLevel(module, entity.EntityType);
            if (level == AuditLevel.Off)
                continue;

            if (PendingAudit.Capture(entry, entity, module, level, policy, owned) is { } change)
                changes.Add(change);
        }

        if (changes.Count == 0)
            return null;

        var sink = Sink(context);
        var header = AuditRecordHeader.Of(scope, now, user);
        foreach (var change in changes.Where(c => !c.IsWaitingForTheSave))
        {
            sink.Add(change.ToRecord(header, Guid.CreateVersion7(now)));
        }

        var waiting = changes.Where(c => c.IsWaitingForTheSave).ToList();
        if (waiting.Count == 0)
            return null;

        var state = _states.GetValue(context, _ => new SaveState());
        state.Waiting = waiting;
        state.Header = header;
        state.Sink = sink;
        return state;
    }

    private SaveState? TakeWaiting(DbContext context) =>
        _states.TryGetValue(context, out var state) && !state.IsNested && state.Waiting is not null ? state : null;

    private static void AddWaitingRecords(SaveState state)
    {
        foreach (var change in state.Waiting!)
        {
            state.Sink!.Add(change.ToRecord(state.Header!, Guid.CreateVersion7(state.Header!.OccurredAt)));
        }

        state.Waiting = null;
    }

    private void Abandon(DbContext? context)
    {
        if (context is not null && _states.TryGetValue(context, out var state) && !state.IsNested)
            End(context, state);
    }

    private void End(DbContext context, SaveState state)
    {
        state.OwnTransaction?.Dispose();   // not committed = rolled back: neither the change nor its records are stored
        _states.Remove(context);
    }

    private IAuditRecordSink Sink(DbContext context)
    {
        // The sink appends to the module's outbox over the scope's DbContext: it must be the one being saved.
        if (!ReferenceEquals(scope.GetService(dbContextType), context))
        {
            throw new InvalidOperationException(
                $"Module '{module}' audits changes of {dbContextType.Name} through its outbox, which uses the "
                + "DbContext of the DI scope. "
                + "Save through that instance (AddDbContext, injected), not one from a factory, pool or 'new'.");
        }

        return scope.GetRequiredKeyedService<IAuditRecordSink>(module);
    }

    private static void StampAuditColumns(
        List<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry> entries,
        DateTimeOffset now,
        string? actor)
    {
        foreach (var entry in entries)
        {
            if (entry.Metadata.FindAnnotation(AuditColumns.Annotation) is null)
                continue;

            if (entry.State == EntityState.Added)
            {
                entry.Property(AuditColumns.CreatedAt).CurrentValue = now;
                entry.Property(AuditColumns.CreatedBy).CurrentValue = actor;
            }
            else if (entry.State == EntityState.Modified)
            {
                foreach (var created in new[] {
                    entry.Property(AuditColumns.CreatedAt),
                    entry.Property(AuditColumns.CreatedBy)
                })
                {
                    created.CurrentValue = created.OriginalValue;
                    created.IsModified = false;
                }
            }
            else
            {
                continue;
            }

            entry.Property(AuditColumns.ChangedAt).CurrentValue = now;
            entry.Property(AuditColumns.ChangedBy).CurrentValue = actor;
        }
    }

    private sealed class SaveState
    {
        public bool IsNested { get; set; }

        public List<PendingAudit>? Waiting { get; set; }

        public AuditRecordHeader? Header { get; set; }

        public IAuditRecordSink? Sink { get; set; }

        public IDbContextTransaction? OwnTransaction { get; set; }
    }
}
