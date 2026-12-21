using Moderato.Results;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Contracts.Orders;

/// <summary>
/// Reservations' synchronous, read-only contract for Payments (implemented in Reservations, registered by <c>ReservationsModule</c>).
/// Runs in the caller's scope: tenant-isolated (another tenant's order is not found).
/// </summary>
public interface IPayableOrders
{
    /// <summary>What there is to pay for an order.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The amount, currency, state and expiry, or <see cref="OrderNotFoundError"/>.</returns>
    Task<Result<PayableOrder, OrderNotFoundError>> GetAsync(OrderId orderId, CancellationToken cancellationToken);
}
