using Moderato.Jobs.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders.Jobs;

/// <summary>
/// At the end of an order's hold: an unpaid order expires (its seats are released from the event). Idempotent: a paid,
/// cancelled or already expired order is left alone; a conflict throws and the retry reloads.
/// </summary>
/// <param name="orders">The orders.</param>
/// <param name="time">The clock.</param>
public sealed class ExpireHoldJob(
    IOrderRepository orders,
    TimeProvider time
) : IJob<ExpireHoldArgs>
{
    /// <summary>The job name.</summary>
    public static string Name => "reservations.expire-hold";

    /// <inheritdoc />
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
