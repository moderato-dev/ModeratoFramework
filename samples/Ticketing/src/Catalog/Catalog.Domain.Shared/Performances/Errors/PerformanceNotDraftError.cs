using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Only a draft can do this (go on sale, change its price list or times).</summary>
/// <param name="State">The performance's state.</param>
public sealed record PerformanceNotDraftError(PerformanceState State) : StateConflictError("performances.not-draft");
