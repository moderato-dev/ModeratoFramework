using Banking.Application.Contracts.Accounts.Events;
using Banking.Domain.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Banking.Infrastructure.Database.Accounts;

public sealed record PublishDailyBalanceSummaryArgs;

public sealed class PublishDailyBalanceSummaryJob(
    BankingDbContext db,
    [FromKeyedServices(BankingNames.Module)] IOutbox outbox
) : IJob<PublishDailyBalanceSummaryArgs>
{
    public static string Name => "banking.publish-daily-balance-summary";
    public const string TimeZone = "Europe/Brussels";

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
