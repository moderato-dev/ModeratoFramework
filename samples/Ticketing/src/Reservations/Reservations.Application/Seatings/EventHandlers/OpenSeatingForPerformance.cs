using Catalog.Application.Contracts.Performances.Events;
using Moderato.Messaging.Abstractions;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings.EventHandlers;

public sealed class OpenSeatingForPerformance(
    ISeatingRepository seatings,
    TimeProvider time
) : IIntegrationEventHandler<PerformancePutOnSaleIntegrationEvent>
{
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
