using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

/// <summary>
/// PutPerformanceOnSale: the performance and its hall; the domain decides and raises the event; save (event → outbox,
/// same commit).
/// </summary>
/// <param name="performances">The performances.</param>
/// <param name="halls">The halls.</param>
/// <param name="time">The clock.</param>
public sealed class PutPerformanceOnSaleHandler(
    IPerformanceRepository performances,
    IHallRepository halls,
    TimeProvider time
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>Success, or why it was refused.</returns>
    public async Task<Result<PutPerformanceOnSaleError>> HandleAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return (PutPerformanceOnSaleError)new PerformanceErrors.NotFound(performanceId);

        var hall = await halls.GetAsync(performance.HallId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Hall {performance.HallId} of performance {performanceId} does not exist.");

        var putOnSale = performance.PutOnSale(hall, time);
        if (putOnSale.IsFailure)
            return (PutPerformanceOnSaleError)putOnSale.Error;

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return (PutPerformanceOnSaleError)saved.Error;

        return Result.Ok();
    }
}
