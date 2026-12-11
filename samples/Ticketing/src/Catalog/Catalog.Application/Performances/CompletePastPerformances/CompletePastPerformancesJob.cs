using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Moderato.Jobs.Abstractions;

namespace Catalog.Application.Performances.CompletePastPerformances;

/// <summary>
/// Daily, per tenant: marks the tenant's performances on sale that have ended as completed (each raises its event → outbox).
/// Idempotent: a completed performance is no longer listed; a performance changed meanwhile fails its save, and the exception
/// retries the job (the retry reloads).
/// </summary>
/// <param name="performances">The performances.</param>
/// <param name="time">The clock.</param>
public sealed class CompletePastPerformancesJob(IPerformanceRepository performances, TimeProvider time) : IJob<CompletePastPerformancesArgs>
{
    /// <summary>The job name (and recurring ID).</summary>
    public const string Name = "catalog.complete-past-performances";

    private const int BatchSize = 100;

    /// <inheritdoc />
    public async Task ExecuteAsync(CompletePastPerformancesArgs args, JobContext context, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        while (true)
        {
            var ended = await performances.ListEndedOnSaleAsync(now, BatchSize, cancellationToken);
            var completed = 0;
            foreach (var performanceId in ended)
                if (await CompleteAsync(performanceId, cancellationToken)) completed++;
            if (ended.Count < BatchSize || completed == 0) return;
        }
    }

    private async Task<bool> CompleteAsync(PerformanceId performanceId, CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null) return false;
        var result = performance.Complete(time);
        if (result.IsFailure) return false;   // changed since it was listed (cancelled, already completed): nothing to do
        var saved = await performances.SaveAsync(performance, cancellationToken);
        return saved.IsFailure ? throw new InvalidOperationException($"Performance {performanceId} changed while completing; retrying.") : true;
    }
}
