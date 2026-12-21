using Catalog.Application.Contracts.Performances;

namespace Catalog.Application.Performances;

public sealed record PerformancePatchModel(PerformancePatch Model, long Version);
