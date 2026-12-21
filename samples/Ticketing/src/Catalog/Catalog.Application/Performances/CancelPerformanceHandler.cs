using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class CancelPerformanceHandler(
    IPerformanceRepository performances,
    TimeProvider time
)
{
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
