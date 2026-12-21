using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Infrastructure.Database.Orders;

/// <summary>
/// Orders in <c>reservations.Orders</c>, whole aggregates, version-guarded; their events go to the outbox in the same
/// save.
/// </summary>
/// <param name="db">The module's DbContext.</param>
/// <param name="outbox">The module's outbox.</param>
/// <param name="dispatcher">Domain events → integration events.</param>
public sealed class OrderRepository(
    ReservationsDbContext db,
    [FromKeyedServices(ReservationsNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IOrderRepository
{
    /// <inheritdoc />
    public Task<Order?> GetAsync(OrderId orderId, CancellationToken cancellationToken) =>
        // tracked: SaveAsync saves what changed
        db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Order order, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(order.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(order, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrderId>> ListNotFinalAsync(
        PerformanceId performanceId,
        CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking()
            .Where(o => o.PerformanceId == performanceId
                && (o.State == OrderState.Pending || o.State == OrderState.AwaitingPayment
                || o.State == OrderState.Paid))
            .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);
}
