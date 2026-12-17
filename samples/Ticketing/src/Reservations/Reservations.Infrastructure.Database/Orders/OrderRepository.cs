using Reservations.Domain.Orders;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Reservations.Infrastructure.Database.Orders;

/// <summary>Orders in <c>reservations.Orders</c>, whole aggregates, version-guarded; their events go to the outbox in the same save.</summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class OrderRepository(
    ReservationsDbContext db, [FromKeyedServices(ReservationsNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IOrderRepository
{
    /// <inheritdoc />
    public async Task<Order?> GetAsync(OrderId orderId, CancellationToken cancellationToken)
    {
        var row = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        return row?.ToDomain();
    }

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Order order, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        var row = await db.Orders.SingleOrDefaultAsync(o => o.Id == order.Id, cancellationToken);
        if (row is null)
        {
            if (order.Version != 0) return new ConcurrencyConflictError();
            row = new OrderRow { Id = order.Id };
            db.Orders.Add(row);
        }

        row.ApplyFrom(order);
        await dispatcher.DispatchAsync(order.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(row, order, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrderId>> ListNotFinalAsync(PerformanceId performanceId, CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking()
            .Where(o => o.PerformanceId == performanceId
                && (o.State == OrderState.Pending || o.State == OrderState.AwaitingPayment || o.State == OrderState.Paid))
            .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);
}
