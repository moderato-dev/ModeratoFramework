using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;
using Moderato.Messaging.Abstractions;

namespace Reservations.Application.Seatings.SellSeats;

/// <summary>
/// An order was paid: its seats are sold. Idempotent. A seat someone else took after the hold lapsed (the payment arrived in time,
/// the relay later) is rejected to the dead letters for the back office: a documented race, no lock across the two aggregates.
/// </summary>
/// <param name="seatings">The seatings.</param>
/// <param name="time">The clock.</param>
public sealed class SellOrderSeats(ISeatingRepository seatings, TimeProvider time) : IIntegrationEventHandler<OrderPaidIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(OrderPaidIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var seating = await seatings.GetAsync(integrationEvent.PerformanceId, cancellationToken);
        if (seating is null) return MessageOutcome.Reject(new SeatingNotFoundError(integrationEvent.PerformanceId));
        var sold = seating.Sell(integrationEvent.OrderId, integrationEvent.Seats, time);
        if (sold.IsFailure) return MessageOutcome.Reject(sold.Error);
        var saved = await seatings.SaveAsync(seating, cancellationToken);
        return saved.Match(() => MessageOutcome.Handled, MessageOutcome.Retry);
    }
}
