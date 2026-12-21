using Catalog.Application.Contracts.Performances;
using Moderato.Messaging.Abstractions;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings.EventHandlers;

/// <summary>
/// Catalog put a performance on sale: open its seating (every seat free). Idempotent: a redelivery finds the seating
/// (keyed by the performance) and is done; a concurrent first delivery loses the insert and retries into that case.
/// </summary>
/// <param name="seatings">The seatings.</param>
/// <param name="time">The clock.</param>
public sealed class OpenSeatingForPerformance(
    ISeatingRepository seatings,
    TimeProvider time
) : IIntegrationEventHandler<PerformancePutOnSaleIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        PerformancePutOnSaleIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var performanceId = new PerformanceId(integrationEvent.PerformanceId.Value);
        if (await seatings.GetAsync(performanceId, cancellationToken) is not null)
            return MessageOutcome.Handled;

        var seating = Seating.Open(performanceId, integrationEvent.StartsAt, integrationEvent.EndsAt,
            integrationEvent.Seats.Select(seat => Seat.Free(seat.Seat, seat.Row, seat.Zone)), time);
        var saved = await seatings.SaveAsync(seating, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
