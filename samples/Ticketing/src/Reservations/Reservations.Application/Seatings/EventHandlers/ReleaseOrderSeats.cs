using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.Domain.Shared.Seatings.Errors;

namespace Reservations.Application.Seatings.EventHandlers;

public sealed class ReleaseOrderSeats(
    ISeatingRepository seatings
) : IIntegrationEventHandler<OrderCancelledIntegrationEvent>,
    IIntegrationEventHandler<OrderExpiredIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        OrderCancelledIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        ReleaseAsync(
            (integrationEvent ?? throw new ArgumentNullException(nameof(integrationEvent))).PerformanceId,
            integrationEvent.OrderId,
            cancellationToken);

    public Task<MessageOutcome> HandleAsync(
        OrderExpiredIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        ReleaseAsync(
            (integrationEvent ?? throw new ArgumentNullException(nameof(integrationEvent))).PerformanceId,
            integrationEvent.OrderId,
            cancellationToken);

    private async Task<MessageOutcome> ReleaseAsync(
        PerformanceId performanceId,
        OrderId orderId,
        CancellationToken cancellationToken)
    {
        var seating = await seatings.GetAsync(performanceId, cancellationToken);
        if (seating is null)
            return MessageOutcome.From(new SeatingErrors.NotFound(performanceId));

        if (!seating.Release(orderId))
            return MessageOutcome.Handled;

        var saved = await seatings.SaveAsync(seating, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
