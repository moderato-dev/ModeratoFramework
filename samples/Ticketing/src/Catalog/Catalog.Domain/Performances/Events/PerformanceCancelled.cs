using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Domain;

namespace Catalog.Domain.Performances.Events;

/// <summary>The performance was cancelled.</summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="HallId">Its hall.</param>
/// <param name="CancelledAt">When.</param>
/// <param name="IsCancelledWhileOnSale">Whether tickets were on sale (sellers have to refund).</param>
public sealed record PerformanceCancelled(
    PerformanceId PerformanceId,
    HallId HallId,
    DateTimeOffset CancelledAt,
    bool IsCancelledWhileOnSale) : IDomainEvent;
