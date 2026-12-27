using Catalog.Application.Contracts.Performances.Events;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;
using Reservations.Application.Orders.Jobs;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings.EventHandlers;

public sealed class CloseSalesForCancelledPerformance(
    ISeatingRepository seatings,
    IOrderRepository orders,
    IJobScheduler jobs
) : IIntegrationEventHandler<PerformanceCancelledIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        PerformanceCancelledIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var performanceId = new PerformanceId(integrationEvent.PerformanceId.Value);
        var seating = await seatings.GetAsync(performanceId, cancellationToken);
        if (seating is null)
        {
            return integrationEvent.IsCancelledWhileOnSale
                ? throw new InvalidOperationException(
                    $"Performance {performanceId} was cancelled while on sale, but its seating is not open yet; "
                    + "retrying later.")
                : MessageOutcome.Handled;
        }

        foreach (var orderId in await orders.ListNotFinalAsync(performanceId, cancellationToken))
            await jobs.EnqueueAsync(new CancelOrderArgs(orderId, CancellationReason.PerformanceCancelled),
                JobOptions.Deduplicate($"cancel-order:{orderId}"), cancellationToken);
        if (!seating.Close(SalesClosedReason.Cancelled))
            return MessageOutcome.Handled;

        var saved = await seatings.SaveAsync(seating, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
