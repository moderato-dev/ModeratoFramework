using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Domain;

namespace Catalog.Domain.Performances.Events;

public sealed record PerformanceCompleted(
    PerformanceId PerformanceId,
    HallId HallId,
    DateTimeOffset CompletedAt) : IDomainEvent;
