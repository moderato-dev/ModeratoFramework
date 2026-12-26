using Microsoft.EntityFrameworkCore;

namespace Moderato.Idempotency.EntityFrameworkCore;

/// <summary>Idempotency record retention, for a module's recurring cleanup job.</summary>
public static class IdempotencyRetentionExtensions
{
    /// <summary>Deletes records that expired at <paramref name="now"/> in batches of <paramref name="batchSize"/>
    /// (short transactions, small lock footprint). The store already treats them as absent; this only keeps the table
    /// small.</summary>
    /// <returns>The number of rows deleted.</returns>
    public static async Task<int> DeleteExpiredIdempotencyRecordsAsync(
        this DbContext db,
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        var total = 0;
        int deleted;
        do
        {
            deleted = await db.Set<IdempotencyRecordRow>()
                .Where(record => record.ExpiresAt <= now)
                .Take(batchSize)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
            total += deleted;
        }
        while (deleted == batchSize);

        return total;
    }
}
