using Catalog.Application.Contracts.Performances;
using Moderato.Messaging.Abstractions;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings.EventHandlers;

/// <summary>
/// Catalog completed a performance: its seating takes no more holds. Idempotent; a performance Reservations never sold
/// is ignored.
/// </summary>
/// <param name="seatings">The seatings.</param>
public sealed class CloseSalesForCompletedPerformance(
    ISeatingRepository seatings
) : IIntegrationEventHandler<PerformanceCompletedIntegrationEvent>
{
    /// <inheritdoc />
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
