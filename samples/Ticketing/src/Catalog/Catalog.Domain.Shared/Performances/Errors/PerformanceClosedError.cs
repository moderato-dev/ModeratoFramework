using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The performance is cancelled or completed: nothing about it changes any more.</summary>
/// <param name="State">The performance's state.</param>
public sealed record PerformanceClosedError(PerformanceState State) : StateConflictError("performances.closed");
