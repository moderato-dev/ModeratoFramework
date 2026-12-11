using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>The performance is cancelled or completed: nothing about it changes any more (422).</summary>
/// <param name="State">The performance's state.</param>
public sealed record PerformanceClosedError(PerformanceState State) : DomainError("performances.closed");
