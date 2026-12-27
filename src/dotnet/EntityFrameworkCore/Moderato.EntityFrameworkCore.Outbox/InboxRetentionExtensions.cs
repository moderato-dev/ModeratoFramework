using Microsoft.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>Inbox retention: the module's clean-up runs it (<see cref="ModuleTablesOptions"/>).</summary>
public static class InboxRetentionExtensions
{
    /// <summary>Deletes inbox rows processed before <paramref name="processedBefore"/> in batches of
    /// <paramref name="batchSize"/>. Keep them longer than a message can be redelivered (relay retries, dead-letter
    /// replay): a deleted row lets a late redelivery run the handler again.</summary>
    /// <returns>The number of rows deleted.</returns>
    public static async Task<int> DeleteInboxMessagesProcessedBeforeAsync(
        this DbContext db,
        DateTimeOffset processedBefore,
        int batchSize,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        var total = 0;
        int deleted;
        do
        {
            deleted = await db.Set<InboxMessageRow>()
                .Where(r => r.ProcessedAt < processedBefore)
                .Take(batchSize)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
            total += deleted;
        }
        while (deleted == batchSize);

        return total;
    }
}
