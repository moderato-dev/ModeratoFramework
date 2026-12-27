using Catalog.Application.Contracts.Performances.Events;
using Moderato.Messaging.Abstractions;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings.EventHandlers;

public sealed class CloseSalesForCompletedPerformance(
    ISeatingRepository seatings
) : IIntegrationEventHandler<PerformanceCompletedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        PerformanceCompletedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var seating = await seatings.GetAsync(
            new PerformanceId(integrationEvent.PerformanceId.Value),
            cancellationToken);
        if (seating is null || !seating.Close(SalesClosedReason.Completed))
            return MessageOutcome.Handled;

        var saved = await seatings.SaveAsync(seating, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
