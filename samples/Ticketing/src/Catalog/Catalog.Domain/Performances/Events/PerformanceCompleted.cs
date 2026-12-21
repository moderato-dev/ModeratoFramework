using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Domain;

namespace Catalog.Domain.Performances.Events;

/// <summary>The performance took place: it ended while on sale.</summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="HallId">Its hall.</param>
/// <param name="CompletedAt">When it was marked completed.</param>
public sealed record PerformanceCompleted(
    PerformanceId PerformanceId,
    HallId HallId,
    DateTimeOffset CompletedAt) : IDomainEvent;
