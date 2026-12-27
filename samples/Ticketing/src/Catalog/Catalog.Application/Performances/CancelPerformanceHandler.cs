using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed record CancelPerformanceCommand(PerformanceId PerformanceId);

public sealed class CancelPerformanceHandler(
    IPerformanceRepository performances,
    TimeProvider time
) : ICommandHandler<CancelPerformanceCommand, Result<CancelPerformanceError>>
{
    public async Task<Result<CancelPerformanceError>> HandleAsync(
        CancelPerformanceCommand command,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(command.PerformanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(command.PerformanceId);

        var cancelled = performance.Cancel(time);
        if (cancelled.IsFailure)
            return cancelled.Failure;

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
