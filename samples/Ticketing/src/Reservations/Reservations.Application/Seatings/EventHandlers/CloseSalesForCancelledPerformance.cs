using Catalog.Application.Contracts.Performances;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;
using Reservations.Application.Orders.Jobs;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Seatings.EventHandlers;

/// <summary>
/// Catalog cancelled a performance: the seating takes no more holds, and every order that is not final is cancelled one
/// by one by <see cref="CancelOrderJob"/> (enqueued first, deduplicated per order: the scheduler is not transactional,
/// and the jobs are idempotent). A draft never had a seating: nothing to do. A performance on sale whose put-on-sale
/// has not arrived yet (out of order): thrown, so the delivery is retried later.
/// </summary>
/// <param name="seatings">The seatings.</param>
/// <param name="orders">The orders.</param>
/// <param name="jobs">The job scheduler.</param>
public sealed class CloseSalesForCancelledPerformance(
    ISeatingRepository seatings,
    IOrderRepository orders,
    IJobScheduler jobs
) : IIntegrationEventHandler<PerformanceCancelledIntegrationEvent>
{
    /// <inheritdoc />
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
