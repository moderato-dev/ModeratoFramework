using Catalog.Application.Contracts.Performances.Requests;

namespace Catalog.Application.Performances;

public sealed record PerformancePatchModel(PerformancePatch Model, long Version);
