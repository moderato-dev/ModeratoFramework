using Reservations.Domain.Orders;
using Moderato.Jobs.Abstractions;

namespace Reservations.Application.Orders.ExpireHold;

/// <summary>
/// At the end of an order's hold: an unpaid order expires (its seats are released from the event). Idempotent: a paid, cancelled or
/// already expired order is left alone; a conflict throws and the retry reloads.
/// </summary>
/// <param name="orders">The orders.</param>
/// <param name="time">The clock.</param>
public sealed class ExpireHoldJob(IOrderRepository orders, TimeProvider time) : IJob<ExpireHoldArgs>
{
    /// <summary>The job name.</summary>
    public const string Name = "reservations.expire-hold";

    /// <inheritdoc />
    public async Task ExecuteAsync(ExpireHoldArgs args, JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var order = await orders.GetAsync(args.OrderId, cancellationToken)
            ?? throw new PermanentJobFailureException($"Order {args.OrderId} does not exist.");
        if (!order.Expire(time)) return;
        var saved = await orders.SaveAsync(order, cancellationToken);
        if (saved.IsFailure) throw new InvalidOperationException($"Order {args.OrderId} changed while expiring; retrying.");
    }
}
