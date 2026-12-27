using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed record PutPerformanceOnSaleCommand(PerformanceId PerformanceId);

public sealed class PutPerformanceOnSaleHandler(
    IPerformanceRepository performances,
    IHallRepository halls,
    TimeProvider time
) : ICommandHandler<PutPerformanceOnSaleCommand, Result<PutPerformanceOnSaleError>>
{
    public async Task<Result<PutPerformanceOnSaleError>> HandleAsync(
        PutPerformanceOnSaleCommand command,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(command.PerformanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(command.PerformanceId);

        var hall = await halls.GetAsync(performance.HallId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Hall {performance.HallId} of performance {command.PerformanceId} does not exist.");

        var putOnSale = performance.PutOnSale(hall, time);
        if (putOnSale.IsFailure)
            return putOnSale.Failure;

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
