using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

/// <summary>CancelPerformance: the domain decides and raises the event; save (event → outbox, same commit).</summary>
/// <param name="performances">The performances.</param>
/// <param name="time">The clock.</param>
public sealed class CancelPerformanceHandler(
    IPerformanceRepository performances,
    TimeProvider time
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why it was refused.</returns>
    public async Task<Result<CancelPerformanceError>> HandleAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return (CancelPerformanceError)new PerformanceErrors.NotFound(performanceId);

        var cancelled = performance.Cancel(time);
        if (cancelled.IsFailure)
            return (CancelPerformanceError)cancelled.Error;

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return (CancelPerformanceError)saved.Error;

        return Result.Ok();
    }
}
