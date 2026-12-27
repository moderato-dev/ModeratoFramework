using Catalog.Domain.Shared.Performances;

namespace Catalog.Application.Contracts.Performances.Responses;

/// <summary>A performance's price list and state.</summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="State">Its state: the prices are final from <see cref="PerformanceState.OnSale"/> on.</param>
/// <param name="Prices">The prices (complete once on sale).</param>
public sealed record PerformancePriceList(
    PerformanceId PerformanceId,
    PerformanceState State,
    IReadOnlyList<PerformancePrice> Prices);
