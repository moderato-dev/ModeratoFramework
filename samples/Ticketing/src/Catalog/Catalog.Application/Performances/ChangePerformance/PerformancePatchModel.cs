using Catalog.Application.Contracts.Performances;

namespace Catalog.Application.Performances.ChangePerformance;

/// <summary>The current patchable values of a performance and the version they were read at (guards the save).</summary>
/// <param name="Model">The current values.</param>
/// <param name="Version">The version read.</param>
public sealed record PerformancePatchModel(PerformancePatch Model, long Version);
