using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class PutPerformanceOnSaleHandler(
    IPerformanceRepository performances,
    IHallRepository halls,
    TimeProvider time
)
{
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
