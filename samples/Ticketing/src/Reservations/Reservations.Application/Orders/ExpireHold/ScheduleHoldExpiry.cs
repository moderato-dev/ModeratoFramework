using Reservations.Application.Contracts.Orders;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Reservations.Application.Orders.ExpireHold;

/// <summary>
/// An order was placed: schedule <see cref="ExpireHoldJob"/> at the end of its hold. From the subscriber, not the use case (the
/// scheduler is not transactional); deduplicated per order, so a redelivery schedules once.
/// </summary>
/// <param name="jobs">The job scheduler.</param>
public sealed class ScheduleHoldExpiry(IJobScheduler jobs) : IIntegrationEventHandler<OrderPlacedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(OrderPlacedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await jobs.ScheduleAsync(new ExpireHoldArgs(integrationEvent.OrderId), integrationEvent.ExpiresAt,
            JobOptions.Deduplicate($"expire-hold:{integrationEvent.OrderId}"), cancellationToken);
        return MessageOutcome.Handled;
    }
}
