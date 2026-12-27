using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Contracts.Performances.Queries;

/// <summary>The current titles of performances: one per performance that exists in the tenant.</summary>
/// <param name="PerformanceIds">The performances.</param>
public sealed record GetTitlesQuery(
    IReadOnlyCollection<PerformanceId> PerformanceIds
) : IQuery<IReadOnlyDictionary<PerformanceId, string>>;
