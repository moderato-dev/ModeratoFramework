using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>Only a performance on sale can be completed (422).</summary>
/// <param name="State">The performance's state.</param>
public sealed record PerformanceNotOnSaleError(PerformanceState State) : DomainError("performances.not-on-sale");
