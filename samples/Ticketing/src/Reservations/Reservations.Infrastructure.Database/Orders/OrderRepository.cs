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

public sealed class OrderRepository(
    ReservationsDbContext db,
    [FromKeyedServices(ReservationsNames.Module)] IOutbox outbox,
    IDomainEventDispatcher dispatcher
) : IOrderRepository
{
    public Task<Order?> GetAsync(OrderId orderId, CancellationToken cancellationToken) =>
        // tracked: SaveAsync saves what changed
        db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);

    // Stored, events included, by the save of the seating it was placed on.
    public void Add(Order placed) => db.AddAggregate(placed);

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Order order, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(order.DequeueEvents(), outbox, cancellationToken);
        return await db.SaveAggregateAsync(order, cancellationToken);
    }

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

    public async Task<IReadOnlyList<OrderId>> ListUnpaidAsync(
        string customerId,
        CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking()
            .Where(o => o.CustomerId == customerId
                && (o.State == OrderState.Pending || o.State == OrderState.AwaitingPayment))
            .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);
}
