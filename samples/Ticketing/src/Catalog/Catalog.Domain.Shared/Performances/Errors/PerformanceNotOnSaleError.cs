using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Only a performance on sale can be completed.</summary>
/// <param name="State">The performance's state.</param>
public sealed record PerformanceNotOnSaleError(PerformanceState State) : StateConflictError("performances.not-on-sale");
