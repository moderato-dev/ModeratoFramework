using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Moderato.Messaging;

namespace Moderato.EntityFrameworkCore.Outbox;

internal sealed class EntityFrameworkOutboxStore(
    DbContext db,
    TimeProvider time
) : IOutboxStore
{
    public const int LastErrorMaxLength = 2000;

    // READPAST skips rows another relay is leasing; UPDLOCK, ROWLOCK hold the chosen ones, so two relays never get the
    // same message. OUTPUT order is not guaranteed: sorted below.
    // SET: READPAST fails above REPEATABLE READ, and a pooled connection keeps the level of a TransactionScope.
    private static string LeaseSql(string table) => $"""
        SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
        WITH batch AS (
            SELECT TOP (@maxCount) *
            FROM {table} WITH (UPDLOCK, READPAST, ROWLOCK)
            WHERE [RetryAt] IS NOT NULL AND [RetryAt] <= @now AND ([LeasedUntil] IS NULL OR [LeasedUntil] <= @now)
            ORDER BY [OccurredAt], [Sequence]
        )
        UPDATE batch SET [LeasedUntil] = @leasedUntil
        OUTPUT inserted.*;
        """;

    private static readonly JsonSerializerOptions HeaderOptions = new(JsonSerializerDefaults.General);

    public void Append(MessageEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        db.Add(new OutboxMessageRow
        {
            MessageId = envelope.MessageId,
            Type = envelope.Type,
            Source = envelope.Source,
            OccurredAt = envelope.OccurredAt,
            Body = envelope.Body.ToArray(),
            Headers = JsonSerializer.Serialize(envelope.Headers, HeaderOptions),
            PartitionKey = envelope.PartitionKey,
            RetryAt = time.GetUtcNow(),
        });
    }

    public async Task<IReadOnlyList<OutboxMessage>> LeaseBatchAsync(
        int maxCount,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(leaseDuration.Ticks, nameof(leaseDuration));

        var now = time.GetUtcNow();
        // the table name comes from the model, delimited; values are parameters
        var sql = LeaseSql(TableName<OutboxMessageRow>(db));
        var rows = await db.Set<OutboxMessageRow>()
            .FromSqlRaw(
                sql,
                new SqlParameter("@maxCount", SqlDbType.Int) { Value = maxCount },
                new SqlParameter("@now", SqlDbType.DateTimeOffset) { Value = now },
                new SqlParameter("@leasedUntil", SqlDbType.DateTimeOffset) { Value = now + leaseDuration })
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. rows.OrderBy(r => r.OccurredAt).ThenBy(r => r.Sequence).Select(ToMessage)];
    }

    public Task MarkSentAsync(IReadOnlyCollection<Guid> messageIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messageIds);
        if (messageIds.Count == 0)
            return Task.CompletedTask;

        // Sent rows are deleted: the outbox is a queue, kept small for the lease query; history lives in the audit
        // module, the traces and the consumers' inboxes. A late failure then finds no row: the message stays sent.
        var ids = messageIds.ToArray();
        return db.Set<OutboxMessageRow>().Where(r => ids.Contains(r.MessageId)).ExecuteDeleteAsync(cancellationToken);
    }

    public Task MarkFailedAsync(
        Guid messageId,
        string lastError,
        DateTimeOffset? retryAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lastError);
        var error = lastError.Length > LastErrorMaxLength ? lastError[..LastErrorMaxLength] : lastError;
        return db.Set<OutboxMessageRow>()
            .Where(r => r.MessageId == messageId)
            .ExecuteUpdateAsync(
                row => row
                    .SetProperty(r => r.FailedAttempts, r => r.FailedAttempts + 1)
                    .SetProperty(r => r.LastError, error)
                    .SetProperty(r => r.RetryAt, retryAt)
                    .SetProperty(r => r.LeasedUntil, (DateTimeOffset?)null),
                cancellationToken);
    }

    public Task PostponeAsync(
        IReadOnlyCollection<Guid> messageIds,
        DateTimeOffset until,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messageIds);
        var ids = messageIds.ToArray();
        return db.Set<OutboxMessageRow>()
            .Where(r => ids.Contains(r.MessageId) && r.RetryAt != null)
            .ExecuteUpdateAsync(
                row => row
                    .SetProperty(r => r.RetryAt, until)
                    .SetProperty(r => r.LeasedUntil, (DateTimeOffset?)null),
                cancellationToken);
    }

    public async Task<OutboxBacklog> GetBacklogAsync(CancellationToken cancellationToken)
    {
        var messages = db.Set<OutboxMessageRow>().AsNoTracking();
        var pending = await messages.CountAsync(r => r.RetryAt != null, cancellationToken).ConfigureAwait(false);
        var deadLettered = await messages.CountAsync(r => r.RetryAt == null, cancellationToken).ConfigureAwait(false);
        var oldest = pending == 0
            ? null
            : await messages.Where(r => r.RetryAt != null).MinAsync(
                r => (DateTimeOffset?)r.OccurredAt,
                cancellationToken).ConfigureAwait(false);
        return new OutboxBacklog(pending, deadLettered, oldest);
    }

    internal static string TableName<TRow>(DbContext db)
    {
        var entityType = db.Model.FindEntityType(typeof(TRow)) ?? throw new InvalidOperationException(
            $"{db.GetType().Name} does not map the Moderato outbox: call modelBuilder.ApplyModeratoOutbox() in "
            + "OnModelCreating.");
        return db.GetService<ISqlGenerationHelper>().DelimitIdentifier(
            entityType.GetTableName()!,
            entityType.GetSchema());
    }

    private static OutboxMessage ToMessage(OutboxMessageRow row) => new(
        new MessageEnvelope
        {
            MessageId = row.MessageId,
            Type = row.Type,
            Source = row.Source,
            OccurredAt = row.OccurredAt,
            Body = row.Body,
            Headers = JsonSerializer.Deserialize<Dictionary<string, string>>(row.Headers, HeaderOptions) ?? [],
            PartitionKey = row.PartitionKey,
        },
        row.FailedAttempts);
}
