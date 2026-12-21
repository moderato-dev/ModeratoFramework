using Moderato.Jobs.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders.Jobs;

public sealed class CancelOrderJob(
    IOrderRepository orders,
    TimeProvider time
) : IJob<CancelOrderArgs>
{
    public static string Name => "reservations.cancel-order";

    public async Task<JobOutcome> ExecuteAsync(
        CancelOrderArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var order = await orders.GetAsync(args.OrderId, cancellationToken);
        if (order is null)
            return JobOutcome.From(new OrderErrors.NotFound(args.OrderId));

        if (order.IsFinal)
            return JobOutcome.Succeeded;

        var cancelled = order.Cancel(args.Reason, time);
        if (cancelled.IsFailure)
            // cannot be cancelled for this reason (a paid order by the customer): nothing to do
            return JobOutcome.Succeeded;

        var saved = await orders.SaveAsync(order, cancellationToken);

        return saved.Match(
            success: () => JobOutcome.Succeeded,
            failure: JobOutcome.From
        );
    }
}
