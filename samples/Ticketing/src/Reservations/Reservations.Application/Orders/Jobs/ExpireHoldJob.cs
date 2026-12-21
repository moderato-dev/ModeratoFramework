using Moderato.Jobs.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders.Jobs;

public sealed class ExpireHoldJob(
    IOrderRepository orders,
    TimeProvider time
) : IJob<ExpireHoldArgs>
{
    public static string Name => "reservations.expire-hold";

    public async Task<JobOutcome> ExecuteAsync(
        ExpireHoldArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var order = await orders.GetAsync(args.OrderId, cancellationToken);
        if (order is null)
            return JobOutcome.From(new OrderErrors.NotFound(args.OrderId));

        if (!order.Expire(time))
            return JobOutcome.Succeeded;

        var saved = await orders.SaveAsync(order, cancellationToken);

        return saved.Match(
            success: () => JobOutcome.Succeeded,
            failure: JobOutcome.From
        );
    }
}
