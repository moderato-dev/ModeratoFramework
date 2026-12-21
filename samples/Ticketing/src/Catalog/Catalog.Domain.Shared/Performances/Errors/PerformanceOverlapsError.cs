using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>Another performance in the hall is too close: they overlap, or leave less than the turnaround between them.</summary>
/// <param name="OtherPerformanceId">The performance in the way.</param>
/// <param name="TurnaroundMinutes">The minutes the hall needs between two performances.</param>
public sealed record PerformanceOverlapsError(PerformanceId OtherPerformanceId, int TurnaroundMinutes) : RuleViolationError("performances.overlaps");
