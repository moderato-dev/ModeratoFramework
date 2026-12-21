using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed class GetPerformanceHandler(
    IPerformanceRepository performances
)
{
    public async Task<Result<PerformanceResponse, PerformanceErrors.NotFound>> HandleAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(performanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(performanceId);

        return performance.ToResponse();
    }
}
