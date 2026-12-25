using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Results;

namespace Catalog.Application.Contracts.Performances;

/// <summary>
/// Catalog's synchronous, read-only contract for other modules (implemented in Catalog, registered by
/// <c>CatalogModule</c>). Runs in the caller's scope: tenant-isolated like any Catalog read (another tenant's
/// performance is not found).
/// </summary>
public interface ICatalogPerformances
{
    /// <summary>The performance's price list and state.</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The price list, or <see cref="PerformanceErrors.NotFound"/>.</returns>
    Task<Result<PerformancePriceList, PerformanceErrors.NotFound>> GetPriceListAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken);

    /// <summary>The current titles of performances, for a list in another module.</summary>
    /// <param name="performanceIds">The performances.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>A title per performance that exists.</returns>
    Task<IReadOnlyDictionary<PerformanceId, string>> GetTitlesAsync(
        IReadOnlyCollection<PerformanceId> performanceIds,
        CancellationToken cancellationToken);
}
