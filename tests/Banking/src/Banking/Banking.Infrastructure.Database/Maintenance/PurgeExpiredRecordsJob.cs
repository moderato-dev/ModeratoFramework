using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Jobs.Abstractions;

namespace Banking.Infrastructure.Database.Maintenance;

/// <summary>Arguments of <see cref="PurgeExpiredRecordsJob"/>: none.</summary>
public sealed record PurgeExpiredRecordsArgs;

/// <summary>
/// Recurring in host scope: deletes expired idempotency records and inbox rows older than
/// <see cref="InboxRetention"/> (redeliveries come within minutes; a month is ample). Neither table is tenant-owned.
/// </summary>
public sealed class PurgeExpiredRecordsJob(
    BankingDbContext db,
    TimeProvider time
) : IJob<PurgeExpiredRecordsArgs>
{
    /// <summary>The job name and recurring ID.</summary>
    public static string Name => "banking.purge-expired-records";

    /// <summary>How long a processed message is remembered as a duplicate.</summary>
    public static readonly TimeSpan InboxRetention = TimeSpan.FromDays(30);

    /// <inheritdoc />
    public async Task<JobOutcome> ExecuteAsync(
        PurgeExpiredRecordsArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await db.DeleteExpiredIdempotencyRecordsAsync(now, batchSize: 1000, cancellationToken);
        await db.DeleteInboxMessagesProcessedBeforeAsync(now - InboxRetention, cancellationToken);
        return JobOutcome.Succeeded;
    }
}
