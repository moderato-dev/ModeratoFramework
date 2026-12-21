using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.DiscountCodes;

/// <summary>
/// The orders that redeemed a discount code, for the back office (implemented in the database project).
/// </summary>
public interface IDiscountCodeRedemptionReadStore
{
    /// <summary>The given orders as redemptions, by payment time, then ID.</summary>
    /// <param name="orderIds">The redeeming orders.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The redemptions.</returns>
    Task<IReadOnlyList<DiscountCodeRedemption>> FindAsync(
        IReadOnlyCollection<OrderId> orderIds,
        CancellationToken cancellationToken);
}
