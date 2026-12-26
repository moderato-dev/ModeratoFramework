using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.Jobs.Abstractions;

namespace Banking.Infrastructure.Database.Maintenance;

public sealed record PurgeExpiredRecordsArgs;

public sealed class PurgeExpiredRecordsJob(
    BankingDbContext db,
    TimeProvider time
) : IJob<PurgeExpiredRecordsArgs>
{
    public static string Name => "banking.purge-expired-records";
    public static readonly TimeSpan InboxRetention = TimeSpan.FromDays(30);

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
