using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Application.Seatings.EventHandlers;

public sealed class SellOrderSeats(
    ISeatingRepository seatings,
    TimeProvider time
) : IIntegrationEventHandler<OrderPaidIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        OrderPaidIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var seating = await seatings.GetAsync(integrationEvent.PerformanceId, cancellationToken);
        if (seating is null)
            return MessageOutcome.From(new SeatingErrors.NotFound(integrationEvent.PerformanceId));

        var sold = seating.Sell(integrationEvent.OrderId, integrationEvent.Seats, time);
        if (sold.IsFailure)
            return MessageOutcome.From(sold.Error);

        var saved = await seatings.SaveAsync(seating, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
