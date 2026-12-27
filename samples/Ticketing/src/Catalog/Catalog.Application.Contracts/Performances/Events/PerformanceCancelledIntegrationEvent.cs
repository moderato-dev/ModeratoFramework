using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using Moderato.Contracts;

namespace Catalog.Application.Contracts.Performances.Events;

/// <summary>
/// <c>catalog.performance-cancelled.v1</c>: a performance was cancelled before it started; partition key = performance
/// ID.
/// </summary>
/// <param name="PerformanceId">The performance.</param>
/// <param name="HallId">Its hall.</param>
/// <param name="CancelledAt">When, UTC.</param>
/// <param name="IsCancelledWhileOnSale">Whether tickets were on sale (sellers refund); <see langword="false"/> for a
/// draft.</param>
public sealed record PerformanceCancelledIntegrationEvent(
    PerformanceId PerformanceId,
    HallId HallId,
    DateTimeOffset CancelledAt,
    bool IsCancelledWhileOnSale
) : IIntegrationEvent<PerformanceCancelledIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "catalog.performance-cancelled.v1";
}
