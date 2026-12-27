using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.DiscountCodes;

public interface IDiscountCodeRedemptionReadStore
{
    Task<IReadOnlyList<DiscountCodeRedemption>> FindAsync(
        IReadOnlyCollection<OrderId> orderIds,
        CancellationToken cancellationToken);
}
