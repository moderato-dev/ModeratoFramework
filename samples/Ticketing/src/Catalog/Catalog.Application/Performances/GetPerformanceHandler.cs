using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Performances;

/// <summary>GetPerformance: the performance with its prices and version.</summary>
/// <param name="performances">The performances.</param>
public sealed class GetPerformanceHandler(
    IPerformanceRepository performances
)
{
    /// <summary>Reads the performance.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The performance, or not found (also for another tenant's).</returns>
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
