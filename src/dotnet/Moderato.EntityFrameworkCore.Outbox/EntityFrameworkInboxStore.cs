using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.Messaging;

namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>
/// The inbox of one module, over the scope's DbContext: <see cref="TryBeginAsync"/> stages the row in the handler's
/// unit of work, so it commits with the handler's own <c>SaveChanges</c>. A concurrent duplicate then fails that save
/// on the primary key (subscription, message ID); redelivered, it is a duplicate.
/// </summary>
internal sealed class EntityFrameworkInboxStore(
    DbContext db,
    TimeProvider time
) : IInboxStore
{
    private static string InsertSql(string table) =>
        $"INSERT INTO {table} ([Subscription], [MessageId], [ProcessedAt]) VALUES (@subscription, @messageId, "
        + "@processedAt);";

    public async Task<bool> TryBeginAsync(string subscription, Guid messageId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(subscription);

        if (Find(subscription, messageId) is { } staged)
        {
            // begun in this unit of work (true) or already saved by it (false)
            return staged.State == EntityState.Added;
        }

        var isCompleted = await db.Set<InboxMessageRow>()
            .AsNoTracking()
            .AnyAsync(r => r.Subscription == subscription && r.MessageId == messageId, cancellationToken)
            .ConfigureAwait(false);
        if (isCompleted)
            return false;

        db.Add(
            new InboxMessageRow { Subscription = subscription, MessageId = messageId, ProcessedAt = time.GetUtcNow() });
        return true;
    }

    public async Task CompleteAsync(string subscription, Guid messageId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(subscription);

        var staged = Find(subscription, messageId);
        if (staged is { State: EntityState.Unchanged })
            return;   // the handler's save committed it

        // The handler saved nothing: store only the inbox row, never other changes the handler left unsaved.
        var processedAt = staged?.Entity.ProcessedAt ?? time.GetUtcNow();
        if (staged is not null)
            staged.State = EntityState.Detached;
        // table name from the model, delimited; values are parameters
        var sql = InsertSql(EntityFrameworkOutboxStore.TableName<InboxMessageRow>(db));
        await db.Database.ExecuteSqlRawAsync(
            sql,
            [
                new SqlParameter("@subscription", SqlDbType.NVarChar, 300) { Value = subscription },
                new SqlParameter("@messageId", SqlDbType.UniqueIdentifier) { Value = messageId },
                new SqlParameter("@processedAt", SqlDbType.DateTimeOffset) { Value = processedAt },
            ],
            cancellationToken).ConfigureAwait(false);
    }

    private Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<InboxMessageRow>? Find(
        string subscription,
        Guid messageId)
    {
        var tracker = db.ChangeTracker;
        var isDetecting = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            return tracker.Entries<InboxMessageRow>()
                .FirstOrDefault(
                    e => e.Entity.MessageId == messageId && string.Equals(
                        e.Entity.Subscription,
                        subscription,
                        StringComparison.Ordinal));
        }
        finally
        {
            tracker.AutoDetectChangesEnabled = isDetecting;
        }
    }
}
