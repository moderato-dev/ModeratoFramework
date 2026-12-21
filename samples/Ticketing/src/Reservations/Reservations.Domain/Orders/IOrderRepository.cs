using Moderato.Results;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders;

/// <summary>Orders in and out, whole; plus the orders a cancelled performance has to cancel.</summary>
public interface IOrderRepository
{
    /// <summary>The order, or <see langword="null"/> when the caller's tenant has none with this ID.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The order or <see langword="null"/>.</returns>
    Task<Order?> GetAsync(OrderId orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a new or changed order, guarded by its version, with the integration events of its domain events.
    /// </summary>
    /// <param name="order">The order.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict when it changed since it was loaded.</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(Order order, CancellationToken cancellationToken);

    /// <summary>The performance's orders that are not final (pending, awaiting payment, paid).</summary>
    /// <param name="performanceId">The performance.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>Their IDs.</returns>
    Task<IReadOnlyList<OrderId>> ListNotFinalAsync(PerformanceId performanceId, CancellationToken cancellationToken);
}
