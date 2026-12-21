using Microsoft.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>Idempotency record retention, for a module's recurring cleanup job.</summary>
public static class IdempotencyRetentionExtensions
{
    /// <summary>
    /// Deletes records that expired at <paramref name="now"/> in batches of <paramref name="batchSize"/> (short
    /// transactions, small lock footprint). The store already treats them as absent; this only keeps the table small.
    /// </summary>
    /// <param name="db">The module's DbContext (maps the table with
    /// <see cref="IdempotencyModelBuilderExtensions.ApplyModeratoIdempotency"/>).</param>
    /// <param name="now">The current time, from <see cref="TimeProvider"/>.</param>
    /// <param name="batchSize">Rows per delete statement; positive.</param>
    /// <param name="cancellationToken">Cancels between and during batches.</param>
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
