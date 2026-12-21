using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Banking.Infrastructure.Database.Accounts;

/// <summary>
/// Arguments of <see cref="PublishDailyBalanceSummaryJob"/>: none, the tenant comes from the job's context.
/// </summary>
public sealed record PublishDailyBalanceSummaryArgs;

/// <summary>
/// Recurring per tenant: publishes the tenant's totals through the outbox. A
/// database job (a query and an outbox row, no aggregate), so it lives here; a rerun the same day publishes the same
/// summary again, which consumers upsert by date.
/// </summary>
public sealed class PublishDailyBalanceSummaryJob(
    BankingDbContext db,
    [FromKeyedServices(BankingNames.Module)] IOutbox outbox
) : IJob<PublishDailyBalanceSummaryArgs>
{
    /// <summary>The job name and recurring ID.</summary>
    public static string Name => "banking.publish-daily-balance-summary";

    /// <summary>The time zone of the schedule and of the summary's date.</summary>
    public const string TimeZone = "Europe/Brussels";

    /// <inheritdoc />
    public async Task<JobOutcome> ExecuteAsync(
        PublishDailyBalanceSummaryArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var totals = await db.Accounts.AsNoTracking().Where(a => !a.IsClosed)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Balance = g.Sum(a => a.Balance) })
            .SingleOrDefaultAsync(cancellationToken);
        var date = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(context.ScheduledFor, TimeZoneInfo.FindSystemTimeZoneById(TimeZone)).DateTime);

        outbox.Publish(
            new DailyBalanceSummaryIntegrationEvent(date, totals?.Count ?? 0, totals?.Balance ?? 0m),
            date.ToString("O", null));
        await db.SaveChangesAsync(cancellationToken);
        return JobOutcome.Succeeded;
    }
}
