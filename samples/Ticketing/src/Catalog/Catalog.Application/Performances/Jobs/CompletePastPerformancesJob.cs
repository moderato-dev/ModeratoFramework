using Catalog.Domain.Performances;
using Moderato.Auditing.Abstractions;
using Moderato.Jobs.Abstractions;

namespace Catalog.Application.Performances.Jobs;

public sealed class CompletePastPerformancesJob(
    IPerformanceRepository performances,
    TimeProvider time,
    IAuditScopeFactory audits
) : IJob<CompletePastPerformancesArgs>
{
    public static string Name => "catalog.complete-past-performances";

    private const int BatchSize = 100;

    public async Task<JobOutcome> ExecuteAsync(
        CompletePastPerformancesArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        while (true)
        {
            var ended = await performances.ListEndedOnSaleAsync(now, BatchSize, cancellationToken);
            var completed = 0;
            foreach (var performanceId in ended)
            {
                var performance = await performances.GetAsync(performanceId, cancellationToken);
                if (performance is null || performance.Complete(time).IsFailure)
                    continue;   // changed since it was listed (cancelled, already completed): nothing to do

                using var audit = audits.Begin("audit.performances.completed", ("title", performance.Title.Value));

                var saved = await performances.SaveAsync(performance, cancellationToken);
                if (saved.IsFailure)
                    return JobOutcome.From(saved.Error);   // changed while completing: the attempt retries

                completed++;
            }

            if (ended.Count < BatchSize || completed == 0)
                return JobOutcome.Succeeded;
        }
    }
}
