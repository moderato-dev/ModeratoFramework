using Microsoft.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>Inbox retention, for a module's recurring cleanup job.</summary>
public static class InboxRetentionExtensions
{
    /// <summary>
    /// Deletes inbox rows processed before <paramref name="processedBefore"/>. Keep them longer than a message can be
    /// redelivered (relay retries, dead-letter replay): a deleted row lets a late redelivery run the handler again.
    /// </summary>
    /// <param name="db">The module's DbContext (maps the inbox with
    /// <see cref="OutboxModelBuilderExtensions.ApplyModeratoOutbox"/>).</param>
    /// <param name="processedBefore">The cutoff, from <see cref="TimeProvider"/> (e.g. now minus 30 days).</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>The number of rows deleted.</returns>
    public static Task<int> DeleteInboxMessagesProcessedBeforeAsync(
        this DbContext db,
        DateTimeOffset processedBefore,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Set<InboxMessageRow>().Where(r => r.ProcessedAt < processedBefore).ExecuteDeleteAsync(
            cancellationToken);
    }
}
