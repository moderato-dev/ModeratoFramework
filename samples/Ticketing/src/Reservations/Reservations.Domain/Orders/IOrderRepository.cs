using Moderato.Results;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders;

public interface IOrderRepository
{
    Task<Order?> GetAsync(OrderId orderId, CancellationToken cancellationToken);
    void Add(Order placed);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Order order, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderId>> ListNotFinalAsync(PerformanceId performanceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderId>> ListUnpaidAsync(string customerId, CancellationToken cancellationToken);
}
