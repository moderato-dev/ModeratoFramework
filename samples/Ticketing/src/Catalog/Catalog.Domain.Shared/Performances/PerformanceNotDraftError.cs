using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>Only a draft can do this (go on sale, change its price list or times) (422).</summary>
/// <param name="State">The performance's state.</param>
public sealed record PerformanceNotDraftError(PerformanceState State) : DomainError("performances.not-draft");
