using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Domain;

namespace Catalog.Domain.Performances.Events;

public sealed record PerformanceCancelled(
    PerformanceId PerformanceId,
    HallId HallId,
    DateTimeOffset CancelledAt,
    bool IsCancelledWhileOnSale
) : IDomainEvent;
